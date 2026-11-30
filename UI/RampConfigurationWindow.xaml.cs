using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using StairDrawer.Geometry;
using StairDrawer.Models;

namespace StairDrawer.UI
{
    public partial class RampConfigurationWindow : Window
    {
        private bool _ready;
        private readonly RampParameters _previous;
        private readonly StairDrawingMode _initialDrawingMode;
        internal RampConfigurationWindow(RampParameters previous = null, StairDrawingMode drawingMode = StairDrawingMode.Plan)
        { _previous = previous; _initialDrawingMode = drawingMode; InitializeComponent(); }
        internal RampParameters Parameters { get; private set; }
        internal StairDrawingMode DrawingMode => SectionRadio.IsChecked == true ? StairDrawingMode.Section : StairDrawingMode.Plan;

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            if (_ready || DesignerProperties.GetIsInDesignMode(this)) return;
            if (_previous != null)
            {
                StraightRadio.IsChecked = _previous.LayoutType == RampLayoutType.Straight;
                LShapeRadio.IsChecked = _previous.LayoutType == RampLayoutType.LShape;
                UShapeRadio.IsChecked = _previous.LayoutType == RampLayoutType.UShape;
                UserPathRadio.IsChecked = _previous.LayoutType == RampLayoutType.UserPath;
                RiseBox.Text = _previous.Rise.ToString(CultureInfo.CurrentCulture);
                SlopeBox.Text = _previous.SlopeDenominator.ToString(CultureInfo.CurrentCulture);
                WidthBox.Text = _previous.ClearWidth.ToString(CultureInfo.CurrentCulture);
                LandingBox.Text = _previous.LandingLength.ToString(CultureInfo.CurrentCulture);
                GapBox.Text = _previous.FlightGap.ToString(CultureInfo.CurrentCulture);
                SlabBox.Text = _previous.SlabThickness.ToString(CultureInfo.CurrentCulture);
                RailsCheck.IsChecked = _previous.DrawHandrails;
            }
            PlanRadio.IsChecked = _initialDrawingMode == StairDrawingMode.Plan;
            SectionRadio.IsChecked = _initialDrawingMode == StairDrawingMode.Section;
            _ready = true; UpdatePreview();
        }
        private void OnChanged(object sender, RoutedEventArgs args) { if (_ready) UpdatePreview(); }
        private RampParameters ReadParameters()
        {
            return new RampParameters(UserPathRadio.IsChecked == true ? RampLayoutType.UserPath
                : StraightRadio.IsChecked == true ? RampLayoutType.Straight
                : UShapeRadio.IsChecked == true ? RampLayoutType.UShape : RampLayoutType.LShape,
                Number(RiseBox.Text), Number(SlopeBox.Text), Number(WidthBox.Text), Number(LandingBox.Text),
                Number(GapBox.Text), Number(SlabBox.Text), RailsCheck.IsChecked == true);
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
            try
            {
                RampParameters p = ReadParameters();
                bool custom = p.LayoutType == RampLayoutType.UserPath;
                RampParameters previewParameters = custom ? new RampParameters(RampLayoutType.LShape, p.Rise, p.SlopeDenominator,
                    p.ClearWidth, p.LandingLength, p.FlightGap, p.SlabThickness, p.DrawHandrails) : p;
                RampLayout layout = RampGeometry.CreateLayout(previewParameters);
                bool plan = DrawingMode == StairDrawingMode.Plan;
                Preview.Model = plan ? RampGeometry.CreatePlan(layout) : RampGeometry.CreateSection(layout);
                PreviewTitle.Text = plan ? "Preview mặt bằng" : "Preview mặt cắt triển khai";
                PathHint.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
                GapBox.IsEnabled = p.LayoutType == RampLayoutType.UShape;
                StatusText.Foreground = Brushes.LightGray;
                StatusText.Text = "Phần dốc: " + layout.SlopingLength.ToString("0.#", CultureInfo.CurrentCulture)
                    + " mm · " + layout.Parts.Count(part => part.Sloping) + " vế."
                    + (custom ? " Độ dốc thực tính lại theo tuyến; 1:N là giới hạn dốc tối đa." : "");
                DrawButton.IsEnabled = true;
            }
            catch (ArgumentException error) { ShowError(error.Message); }
            catch (Exception error)
            {
                Trace.TraceError("RAMPDRAW preview failed: {0}", error);
                ShowError("Không thể dựng preview: " + error.Message);
            }
        }
        private void ShowError(string message)
        { Preview.Model = null; StatusText.Foreground = Brushes.Salmon; StatusText.Text = message; DrawButton.IsEnabled = false; }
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
