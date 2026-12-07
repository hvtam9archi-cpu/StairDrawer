using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StairDrawer.UI;
using StairDrawer.Models;
using StairDrawer.Geometry;

internal static class RampPreviewChecks
{
    public static void Run(Application app, string output)
    {
        foreach (string shape in new[] { "StraightRadio", "LShapeRadio", "UShapeRadio", "UserPathRadio" })
        foreach (RampDrawingMode mode in Enum.GetValues(typeof(RampDrawingMode)))
        foreach (bool hasKerb in new[] { true, false })
        foreach (bool stone in mode == RampDrawingMode.FloorDetail ? new[] { false, true } : new[] { false })
        {
            bool plan = mode == RampDrawingMode.Plan, detail = mode == RampDrawingMode.RailingDetail, floor = mode == RampDrawingMode.FloorDetail;
            RampDrawingMode initial = plan ? RampDrawingMode.Section : RampDrawingMode.Plan;
            var window = new RampConfigurationWindow(shape == "StraightRadio" ? new RampConfigurationWindow.Inputs
            {
                LayoutType = RampLayoutType.Straight, Rise = "600", Width = "1500", Landing = "1500", Gap = "200", Slab = "150",
                HasKerb = hasKerb, FloorFinish = stone ? RampFloorFinish.RoughStone : RampFloorFinish.TexturedMortar
            } : null, initial);
            bool Visible(string name) => ((FrameworkElement)window.FindName(name)).Visibility == Visibility.Visible;
            FrameworkElement root = (FrameworkElement)window.Content;
            void Layout()
            {
                root.Measure(new Size(1120, 800)); root.Arrange(new Rect(0, 0, 1120, 800)); root.UpdateLayout();
                app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            }
            Layout();
            typeof(RampConfigurationWindow).GetMethod("OnLoaded", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Invoke(window, new object[] { window, new RoutedEventArgs() });
            if (window.DrawingMode != initial) throw new InvalidOperationException("Previous drawing mode was not restored");
            if (shape == "StraightRadio" && ((RadioButton)window.FindName(shape)).IsChecked != true)
                throw new InvalidOperationException("Previous straight ramp was not restored");
            if (shape == "StraightRadio" && ((RadioButton)window.FindName("KerbRadio")).IsChecked != hasKerb)
                throw new InvalidOperationException("Previous kerb selection was not restored");
            if (shape == "StraightRadio" && ((RadioButton)window.FindName("StoneFloorRadio")).IsChecked != stone)
                throw new InvalidOperationException("Previous floor finish was not restored");
            ((RadioButton)window.FindName(stone ? "StoneFloorRadio" : "MortarFloorRadio")).IsChecked = true;
            ((RadioButton)window.FindName(hasKerb ? "KerbRadio" : "NoKerbRadio")).IsChecked = true;
            ((RadioButton)window.FindName(shape)).IsChecked = true;
            var planOption = (RadioButton)window.FindName("PlanRadio");
            var sectionOption = (RadioButton)window.FindName("SectionRadio");
            var detailOption = (RadioButton)window.FindName("DetailRadio");
            var floorOption = (RadioButton)window.FindName("FloorDetailRadio");
            (floor ? floorOption : detail ? detailOption : plan ? planOption : sectionOption).IsChecked = true;
            if (planOption.IsChecked != plan || sectionOption.IsChecked != (!plan && !detail && !floor)
                || detailOption.IsChecked != detail || floorOption.IsChecked != floor)
                throw new InvalidOperationException("Drawing options are not mutually exclusive");
            if (window.DrawingMode != mode)
                throw new InvalidOperationException("Selected output mode is incorrect");
            Layout();
            var preview = (RampPreview)window.FindName("Preview");
            if (preview.Model == null || !((Button)window.FindName("DrawButton")).IsEnabled)
                throw new InvalidOperationException("Ramp preview failed: " + ((TextBlock)window.FindName("StatusText")).Text);
            if (preview.Model.Polylines.Any(poly => poly.LayerName == StairLayers.RampKerb || poly.LayerName == StairLayers.RampKerbCut) != hasKerb)
                throw new InvalidOperationException("Kerb choice does not control every drawing mode");
            if (preview.Model.Polylines.Any(p => p.LayerName == StairLayers.Concrete) != !plan)
                throw new InvalidOperationException("Preview does not follow selected output mode");
            if (preview.Model.Leaders.Count < (plan ? 1 : 4)) throw new InvalidOperationException("Missing material leaders");
            if (detail && (!preview.Model.Texts.Any(text => text.Text.Contains("A–A"))
                || !preview.Model.Texts.Any(text => text.Text.Contains("B–B"))))
                throw new InvalidOperationException("Railing detail missing identified orthographic sections");
            bool route = !detail && !floor;
            if (window.FindName("SlopeBox") != null || parametersSlope(window) != 12)
                throw new InvalidOperationException("Fixed ramp slope is exposed as an input or changed");
            if (Visible("LayoutFields") != route || Visible("LandingField") != route
                || Visible("RiseField") != (route && shape != "UserPathRadio")
                || Visible("GapField") != (route && shape == "UShapeRadio")
                || Visible("SlabField") == plan || Visible("FinishFields") == plan || Visible("StatusText"))
                throw new InvalidOperationException("Ramp form shows irrelevant inputs or success text");
            var parameters = (RampParameters)typeof(RampConfigurationWindow).GetMethod("ReadParameters", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
            if (shape == "StraightRadio" && parameters.LayoutType != RampLayoutType.Straight)
                throw new InvalidOperationException("Straight selection was not returned to the command");
            if (parameters.HasKerb != hasKerb) throw new InvalidOperationException("Kerb selection was lost");
            if ((parameters.FloorFinish == RampFloorFinish.RoughStone) != stone) throw new InvalidOperationException("Floor finish selection was lost");
            if (floor && preview.Model.Polylines.Any(p => p.LayerName == StairLayers.RampStone) != stone)
                throw new InvalidOperationException("Floor material does not match selected finish");
            var bitmap = new RenderTargetBitmap(1120, 800, 96, 96, PixelFormats.Pbgra32); bitmap.Render(root);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string path = Path.Combine(output, "Ramp-" + shape + (floor ? "-floor-detail" : detail ? "-detail" : plan ? "-plan" : "-section")
                + (stone ? "-stone" : "") + (hasKerb ? "" : "-no-kerb") + ".png");
            using (FileStream stream = File.Create(path)) encoder.Save(stream);
            ((TextBox)window.FindName("RiseBox")).Text = "NaN";
            ((RadioButton)window.FindName("UserPathRadio")).IsChecked = true;
            planOption.IsChecked = true;
            if (!((Button)window.FindName("DrawButton")).IsEnabled)
                throw new InvalidOperationException("Existing path incorrectly requires a rise input");
            ((RadioButton)window.FindName("StraightRadio")).IsChecked = true;
            if (!Visible("RiseField") || ((Button)window.FindName("DrawButton")).IsEnabled)
                throw new InvalidOperationException("Invalid rise cannot be corrected after changing layout");
            ((TextBox)window.FindName("RiseBox")).Text = "600";
            ((TextBox)window.FindName("GapBox")).Text = "invalid";
            ((RadioButton)window.FindName("UShapeRadio")).IsChecked = true;
            if (!Visible("GapField") || ((Button)window.FindName("DrawButton")).IsEnabled || !Visible("StatusText"))
                throw new InvalidOperationException("Invalid U gap cannot be corrected after changing layout");
            ((TextBox)window.FindName("GapBox")).Text = "200";
            ((TextBox)window.FindName("SlabBox")).Text = "invalid";
            if (!((Button)window.FindName("DrawButton")).IsEnabled) throw new InvalidOperationException("Plan validation reads the hidden slab input");
            ((TextBox)window.FindName("SlabBox")).Text = "150";
            ((TextBox)window.FindName("RiseBox")).Text = "invalid";
            ((TextBox)window.FindName("LandingBox")).Text = "invalid";
            ((TextBox)window.FindName("GapBox")).Text = "invalid";
            ((TextBox)window.FindName("WidthBox")).Text = "1800";
            floorOption.IsChecked = true;
            if (!((Button)window.FindName("DrawButton")).IsEnabled || Visible("StatusText")
                || window.RememberInputs().LayoutType != RampLayoutType.UShape || window.RememberInputs().Landing != "invalid")
                throw new InvalidOperationException("Detail validation reads inactive route settings or discards them");
            ((TextBox)window.FindName("WidthBox")).Text = "NaN";
            if (((Button)window.FindName("DrawButton")).IsEnabled) throw new InvalidOperationException("Invalid ramp enabled Draw");
            window.Close(); Console.WriteLine("PASS: " + path);
        }
        foreach (RampFloorFinish finish in Enum.GetValues(typeof(RampFloorFinish)))
        foreach (bool hasKerb in new[] { true, false })
        {
            var floorPreview = new RampPreview { Width=2400, Height=2000,
                Model=RampFloorDetailGeometry.Create(new RampParameters(RampLayoutType.Straight,hasKerb:hasKerb,floorFinish:finish)) };
            floorPreview.Measure(new Size(2400,2000)); floorPreview.Arrange(new Rect(0,0,2400,2000)); floorPreview.UpdateLayout();
            var floorBitmap=new RenderTargetBitmap(2400,2000,96,96,PixelFormats.Pbgra32); floorBitmap.Render(floorPreview);
            var floorEncoder=new PngBitmapEncoder(); floorEncoder.Frames.Add(BitmapFrame.Create(floorBitmap));
            string floorPath=Path.Combine(output,"Ramp-Floor-"+finish+(hasKerb?"-with-kerb":"-no-kerb")+".png");
            using (FileStream stream=File.Create(floorPath)) floorEncoder.Save(stream);
            Console.WriteLine("PASS: "+floorPath);
        }
        var flatBaseSection = new RampPreview { Width=2400, Height=1000,
            Model=RampGeometry.CreateSection(RampGeometry.CreateLayout(new RampParameters(RampLayoutType.Straight))) };
        flatBaseSection.Measure(new Size(2400,1000)); flatBaseSection.Arrange(new Rect(0,0,2400,1000)); flatBaseSection.UpdateLayout();
        var sectionBitmap=new RenderTargetBitmap(2400,1000,96,96,PixelFormats.Pbgra32); sectionBitmap.Render(flatBaseSection);
        var sectionEncoder=new PngBitmapEncoder(); sectionEncoder.Frames.Add(BitmapFrame.Create(sectionBitmap));
        string sectionPath=Path.Combine(output,"Ramp-Horizontal-Base-Section.png");
        using (FileStream stream=File.Create(sectionPath)) sectionEncoder.Save(stream);
        Console.WriteLine("PASS: "+sectionPath);
        var elevation = new RampPreview { Width = 1400, Height = 900,
            Model = RampDetailGeometry.CreateElevation(new RampParameters(RampLayoutType.Straight)) };
        elevation.Measure(new Size(1400, 900)); elevation.Arrange(new Rect(0, 0, 1400, 900)); elevation.UpdateLayout();
        var detailBitmap = new RenderTargetBitmap(1400, 900, 96, 96, PixelFormats.Pbgra32);
        detailBitmap.Render(elevation);
        var detailEncoder = new PngBitmapEncoder(); detailEncoder.Frames.Add(BitmapFrame.Create(detailBitmap));
        string detailPath = Path.Combine(output, "Ramp-Railing-Elevation.png");
        using (FileStream stream = File.Create(detailPath)) detailEncoder.Save(stream);
        Console.WriteLine("PASS: " + detailPath);
        var comparison = new RampPreview { Width = 2600, Height = 1500,
            Model = RampDetailGeometry.CreateProjectionComparison(new RampParameters(RampLayoutType.Straight)) };
        comparison.Measure(new Size(2600, 1500)); comparison.Arrange(new Rect(0, 0, 2600, 1500)); comparison.UpdateLayout();
        var comparisonBitmap = new RenderTargetBitmap(2600, 1500, 96, 96, PixelFormats.Pbgra32);
        comparisonBitmap.Render(comparison);
        var comparisonEncoder = new PngBitmapEncoder(); comparisonEncoder.Frames.Add(BitmapFrame.Create(comparisonBitmap));
        string comparisonPath = Path.Combine(output, "Ramp-Railing-Orthographic.png");
        using (FileStream stream = File.Create(comparisonPath)) comparisonEncoder.Save(stream);
        Console.WriteLine("PASS: " + comparisonPath);
        var withoutKerb = new RampPreview { Width = 2600, Height = 1500,
            Model = RampDetailGeometry.CreateProjectionComparison(new RampParameters(RampLayoutType.Straight, hasKerb: false)) };
        withoutKerb.Measure(new Size(2600, 1500)); withoutKerb.Arrange(new Rect(0, 0, 2600, 1500)); withoutKerb.UpdateLayout();
        var noKerbBitmap = new RenderTargetBitmap(2600, 1500, 96, 96, PixelFormats.Pbgra32); noKerbBitmap.Render(withoutKerb);
        var noKerbEncoder = new PngBitmapEncoder(); noKerbEncoder.Frames.Add(BitmapFrame.Create(noKerbBitmap));
        string noKerbPath = Path.Combine(output, "Ramp-Railing-Orthographic-no-kerb.png");
        using (FileStream stream = File.Create(noKerbPath)) noKerbEncoder.Save(stream);
        Console.WriteLine("PASS: " + noKerbPath);

        double quarter = Math.Tan(Math.PI / 8);
        var circle = new RailingRoute(new[] { new Point2(1600, 0), new Point2(0, 1600),
            new Point2(-1600, 0), new Point2(0, -1600) }, Enumerable.Repeat(quarter, 4), closed: true);
        SaveRailingPreview(output, "RailDraw-Circle-Inox.png", circle, RouteRailingStyle.Ramp);
        var corner = new RailingRoute(new[] { new Point2(0, 0), new Point2(1700, 0), new Point2(4300, 1900) },
            elevations: new[] { 0.0, 0, 300 });
        SaveRailingPreview(output, "RailDraw-Polyline-Sat.png", corner, RouteRailingStyle.Stair);
    }

    private static void SaveRailingPreview(string output, string file, RailingRoute route, RouteRailingStyle style)
    {
        var sheet = new Grid { Background = new SolidColorBrush(Color.FromRgb(26, 28, 33)) };
        sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        foreach (var view in new[] { (Title: "Mặt bằng", Model: RouteRailingGeometry.CreatePlan(route, style)),
            (Title: "Mặt đứng triển khai", Model: RouteRailingGeometry.CreateElevation(route, style)) })
        {
            var panel = new DockPanel { Margin = new Thickness(12) };
            var caption = new TextBlock { Text = view.Title, Foreground = Brushes.White, FontSize = 20, Margin = new Thickness(12) };
            DockPanel.SetDock(caption, Dock.Top);
            panel.Children.Add(caption);
            panel.Children.Add(new RampPreview { Model = view.Model });
            Grid.SetColumn(panel, sheet.Children.Count);
            sheet.Children.Add(panel);
        }
        var size = new Size(1840, 720);
        sheet.Measure(size);
        sheet.Arrange(new Rect(size));
        sheet.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(sheet);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string path = Path.Combine(output, file);
        using (FileStream stream = File.Create(path)) encoder.Save(stream);
        Console.WriteLine("PASS: " + path);
    }

    private static double parametersSlope(RampConfigurationWindow window) =>
        ((RampParameters)typeof(RampConfigurationWindow).GetMethod("ReadParameters", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null)).SlopeDenominator;
}
