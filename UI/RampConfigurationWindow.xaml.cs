using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using StairDrawer.Geometry;
using StairDrawer.Models;

namespace StairDrawer.UI
{
    public partial class RampConfigurationWindow : Window
    {
        private bool _ready;
        private readonly Inputs _previous;
        private readonly RampDrawingMode _initialDrawingMode;
        internal RampConfigurationWindow(Inputs previous = null, RampDrawingMode drawingMode = RampDrawingMode.Plan)
        { _previous = previous; _initialDrawingMode = drawingMode; InitializeComponent(); }
        internal RampParameters Parameters { get; private set; }
        internal RampDrawingMode DrawingMode => FloorDetailRadio.IsChecked == true ? RampDrawingMode.FloorDetail
            : DetailRadio.IsChecked == true ? RampDrawingMode.RailingDetail
            : SectionRadio.IsChecked == true ? RampDrawingMode.Section : RampDrawingMode.Plan;

        private RampLayoutType LayoutType => UserPathRadio.IsChecked == true ? RampLayoutType.UserPath
            : StraightRadio.IsChecked == true ? RampLayoutType.Straight
            : UShapeRadio.IsChecked == true ? RampLayoutType.UShape : RampLayoutType.LShape;
        private bool IsDetail => DrawingMode == RampDrawingMode.RailingDetail || DrawingMode == RampDrawingMode.FloorDetail;
        private bool UsesRise => !IsDetail && LayoutType != RampLayoutType.UserPath;
        private bool UsesGap => !IsDetail && LayoutType == RampLayoutType.UShape;
        private bool UsesFloor => DrawingMode != RampDrawingMode.Plan;
        private RampFloorFinish FloorFinish => StoneFloorRadio.IsChecked == true
            ? RampFloorFinish.RoughStone : RampFloorFinish.TexturedMortar;

        // Keep the dialog inputs separate from the parameters used to draw one view.
        internal sealed class Inputs
        {
            public RampLayoutType LayoutType { get; set; }
            public string Rise { get; set; }
            public string Width { get; set; }
            public string Landing { get; set; }
            public string Gap { get; set; }
            public string Slab { get; set; }
            public bool HasKerb { get; set; }
            public RampFloorFinish FloorFinish { get; set; }
        }

        internal Inputs RememberInputs() => new Inputs
        {
            LayoutType = LayoutType,
            Rise = RiseBox.Text,
            Width = WidthBox.Text,
            Landing = LandingBox.Text,
            Gap = GapBox.Text,
            Slab = SlabBox.Text,
            HasKerb = KerbRadio.IsChecked == true,
            FloorFinish = FloorFinish
        };

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            if (_ready || DesignerProperties.GetIsInDesignMode(this)) return;
            if (_previous != null)
            {
                StraightRadio.IsChecked = _previous.LayoutType == RampLayoutType.Straight;
                LShapeRadio.IsChecked = _previous.LayoutType == RampLayoutType.LShape;
                UShapeRadio.IsChecked = _previous.LayoutType == RampLayoutType.UShape;
                UserPathRadio.IsChecked = _previous.LayoutType == RampLayoutType.UserPath;
                RiseBox.Text = _previous.Rise;
                WidthBox.Text = _previous.Width;
                LandingBox.Text = _previous.Landing;
                GapBox.Text = _previous.Gap;
                SlabBox.Text = _previous.Slab;
                KerbRadio.IsChecked = _previous.HasKerb;
                NoKerbRadio.IsChecked = !_previous.HasKerb;
                MortarFloorRadio.IsChecked = _previous.FloorFinish == RampFloorFinish.TexturedMortar;
                StoneFloorRadio.IsChecked = _previous.FloorFinish == RampFloorFinish.RoughStone;
            }
            PlanRadio.IsChecked = _initialDrawingMode == RampDrawingMode.Plan;
            SectionRadio.IsChecked = _initialDrawingMode == RampDrawingMode.Section;
            DetailRadio.IsChecked = _initialDrawingMode == RampDrawingMode.RailingDetail;
            FloorDetailRadio.IsChecked = _initialDrawingMode == RampDrawingMode.FloorDetail;
            _ready = true; UpdatePreview();
        }
        private void OnChanged(object sender, RoutedEventArgs args) { if (_ready) UpdatePreview(); }
        private RampParameters ReadParameters()
        {
            double width = Number(WidthBox.Text);
            return new RampParameters(IsDetail ? RampLayoutType.Straight : LayoutType,
                rise: UsesRise ? Number(RiseBox.Text) : 600,
                clearWidth: width,
                landingLength: IsDetail ? Math.Max(1400, width) : Number(LandingBox.Text),
                flightGap: UsesGap ? Number(GapBox.Text) : 200,
                slabThickness: UsesFloor ? Number(SlabBox.Text) : 150,
                hasKerb: KerbRadio.IsChecked == true,
                floorFinish: UsesFloor ? FloorFinish : RampFloorFinish.TexturedMortar);
        }
        private static double Number(string text)
        {
            double value;
            if ((!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
                && !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) || !NumericValidation.IsFinite(value))
                throw new ArgumentException("Nhập số hợp lệ vào các ô kích thước.");
            return value;
        }
        private void UpdatePreview()
        {
            LayoutFields.Visibility = LandingField.Visibility = Show(!IsDetail);
            RiseField.Visibility = Show(UsesRise);
            GapField.Visibility = Show(UsesGap);
            SlabField.Visibility = FinishFields.Visibility = Show(UsesFloor);
            StatusText.Text = string.Empty;
            StatusText.Visibility = Visibility.Collapsed;
            try
            {
                RampParameters p = ReadParameters();
                if (DrawingMode == RampDrawingMode.FloorDetail)
                {
                    Preview.Model = RampFloorDetailGeometry.Create(p);
                    PreviewTitle.Text = "Chi tiết sàn dốc";
                    DrawButton.Content = "Vẽ chi tiết sàn dốc";
                    DrawButton.IsEnabled = true;
                    return;
                }
                if (DrawingMode == RampDrawingMode.RailingDetail)
                {
                    Preview.Model = RampDetailGeometry.Create(p);
                    PreviewTitle.Text = "Chi tiết lan can";
                    DrawButton.Content = "Vẽ chi tiết lan can";
                    DrawButton.IsEnabled = true;
                    return;
                }
                bool custom = p.LayoutType == RampLayoutType.UserPath;
                RampParameters previewParameters = custom ? new RampParameters(RampLayoutType.LShape, p.Rise, p.SlopeDenominator,
                    p.ClearWidth, p.LandingLength, p.FlightGap, p.SlabThickness, p.DrawHandrails, p.HasKerb, p.FloorFinish) : p;
                RampLayout layout = RampGeometry.CreateLayout(previewParameters);
                bool plan = DrawingMode == RampDrawingMode.Plan;
                Preview.Model = plan ? RampGeometry.CreatePlan(layout) : RampGeometry.CreateSection(layout);
                PreviewTitle.Text = (plan ? "Mặt bằng" : "Mặt cắt triển khai") + (custom ? " mẫu" : "");
                DrawButton.Content = custom ? "Chọn tuyến và vẽ" : "Vẽ ramp dốc";
                DrawButton.IsEnabled = true;
            }
            catch (ArgumentException error) { ShowError(error.Message); }
            catch (Exception error)
            {
                Trace.TraceError("RAMPDRAW preview failed: {0}", error);
                ShowError("Không thể dựng preview: " + error.Message);
            }
        }
        private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        private void ShowError(string message)
        {
            Preview.Model = null;
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
            DrawButton.IsEnabled = false;
        }
        private void OnDraw(object sender, RoutedEventArgs args)
        {
            try
            {
                Parameters = ReadParameters();
                DialogResult = true;
            }
            catch (ArgumentException error) { ShowError(error.Message); }
            catch (Exception error) { Trace.TraceError("RAMPDRAW dialog failed: {0}", error); ShowError(error.Message); }
        }
        private void OnCancel(object sender, RoutedEventArgs args) { Close(); }
        private void OnTitleDrag(object sender, MouseButtonEventArgs args)
        {
            try { if (args.LeftButton == MouseButtonState.Pressed) DragMove(); }
            catch (InvalidOperationException error) { Trace.TraceWarning("RAMPDRAW title drag: {0}", error); }
        }
    }
}
