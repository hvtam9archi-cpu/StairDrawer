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

internal static class RampPreviewChecks
{
    public static void Run(Application app, string output)
    {
        foreach (string shape in new[] { "StraightRadio", "LShapeRadio", "UShapeRadio", "UserPathRadio" })
        foreach (bool plan in new[] { true, false })
        {
            StairDrawingMode initial = plan ? StairDrawingMode.Section : StairDrawingMode.Plan;
            var window = new RampConfigurationWindow(shape == "StraightRadio" ? new RampParameters(RampLayoutType.Straight) : null, initial);
            FrameworkElement root = (FrameworkElement)window.Content;
            void Layout()
            {
                root.Measure(new Size(1060, 750)); root.Arrange(new Rect(0, 0, 1060, 750)); root.UpdateLayout();
                app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            }
            Layout();
            typeof(RampConfigurationWindow).GetMethod("OnLoaded", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Invoke(window, new object[] { window, new RoutedEventArgs() });
            if (window.DrawingMode != initial) throw new InvalidOperationException("Previous drawing mode was not restored");
            if (shape == "StraightRadio" && ((RadioButton)window.FindName(shape)).IsChecked != true)
                throw new InvalidOperationException("Previous straight ramp was not restored");
            ((RadioButton)window.FindName(shape)).IsChecked = true;
            var planOption = (RadioButton)window.FindName("PlanRadio");
            var sectionOption = (RadioButton)window.FindName("SectionRadio");
            (plan ? planOption : sectionOption).IsChecked = true;
            if (planOption.IsChecked != plan || sectionOption.IsChecked != !plan)
                throw new InvalidOperationException("Drawing options are not mutually exclusive");
            if (window.DrawingMode != (plan ? StairDrawingMode.Plan : StairDrawingMode.Section))
                throw new InvalidOperationException("Selected output mode is incorrect");
            Layout();
            var preview = (RampPreview)window.FindName("Preview");
            if (preview.Model == null || !((Button)window.FindName("DrawButton")).IsEnabled)
                throw new InvalidOperationException("Ramp preview failed: " + ((TextBlock)window.FindName("StatusText")).Text);
            if (preview.Model.Polylines.Any(p => p.LayerName == StairLayers.Concrete) != !plan)
                throw new InvalidOperationException("Preview does not follow selected output mode");
            var parameters = (RampParameters)typeof(RampConfigurationWindow).GetMethod("ReadParameters", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
            if (shape == "StraightRadio" && parameters.LayoutType != RampLayoutType.Straight)
                throw new InvalidOperationException("Straight selection was not returned to the command");
            var bitmap = new RenderTargetBitmap(1060, 750, 96, 96, PixelFormats.Pbgra32); bitmap.Render(root);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string path = Path.Combine(output, "Ramp-" + shape + (plan ? "-plan" : "-section") + ".png");
            using (FileStream stream = File.Create(path)) encoder.Save(stream);
            ((TextBox)window.FindName("RiseBox")).Text = "NaN";
            if (((Button)window.FindName("DrawButton")).IsEnabled) throw new InvalidOperationException("Invalid ramp enabled Draw");
            window.Close(); Console.WriteLine("PASS: " + path);
        }
    }
}
