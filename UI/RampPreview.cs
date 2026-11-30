using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using StairDrawer.Models;

namespace StairDrawer.UI
{
    public sealed class RampPreview : FrameworkElement
    {
        private DrawingModel _model;
        internal DrawingModel Model { get => _model; set { _model = value; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (_model == null || ActualWidth < 20 || ActualHeight < 20) return;
            try { RenderModel(dc); }
            catch (Exception error) { Trace.TraceError("RAMPDRAW preview rendering failed: {0}", error); }
        }
        private void RenderModel(DrawingContext dc)
        {
            Point2[] points = _model.Polylines.SelectMany(p => p.Vertices)
                .Concat(_model.Lines.SelectMany(l => new[] { l.Start, l.End }))
                .Concat(_model.Texts.Select(t => t.Position))
                .Concat(_model.Dimensions.SelectMany(d => new[] { d.First, d.Second, d.Start, d.End, d.TextPosition })).ToArray();
            if (points.Length == 0) return;
            double minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
            double scale = Math.Min((ActualWidth - 60) / Math.Max(1, maxX - minX), (ActualHeight - 60) / Math.Max(1, maxY - minY));
            double xOffset = (ActualWidth - (maxX - minX) * scale) * .5;
            double yOffset = (ActualHeight - (maxY - minY) * scale) * .5;
            Point Screen(Point2 p) => new Point(xOffset + (p.X - minX) * scale, yOffset + (maxY - p.Y) * scale);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            foreach (PolylinePrimitive poly in _model.Polylines)
            {
                var path = new StreamGeometry();
                using (StreamGeometryContext context = path.Open())
                {
                    context.BeginFigure(Screen(poly.Vertices[0]), poly.Closed, poly.Closed);
                    context.PolyLineTo(poly.Vertices.Skip(1).Select(Screen).ToArray(), true, false);
                }
                Brush fill = poly.LayerName == StairLayers.Concrete ? new SolidColorBrush(Color.FromRgb(30, 58, 90)) : null;
                dc.DrawGeometry(fill, new Pen(Colour(poly.LayerName), Math.Max(1, poly.GlobalWidth * scale)), path);
            }
            foreach (LinePrimitive line in _model.Lines) dc.DrawLine(new Pen(Colour(line.LayerName), 1), Screen(line.Start), Screen(line.End));
            foreach (TextPrimitive text in _model.Texts)
                Label(dc, Screen(text.Position), text.Text, Math.Max(8, Math.Min(14, text.Height * scale)), -text.Rotation * 180 / Math.PI, Colour(text.LayerName));
            foreach (DimensionPrimitive dimension in _model.Dimensions)
            {
                Point a = Screen(dimension.Start), b = Screen(dimension.End);
                var pen = new Pen(Brushes.CornflowerBlue, .8);
                dc.DrawLine(pen, Screen(dimension.First), a); dc.DrawLine(pen, Screen(dimension.Second), b); dc.DrawLine(pen, a, b);
                foreach (Point at in new[] { a, b }) dc.DrawLine(pen, at - new Vector(2, -2), at + new Vector(2, -2));
                double angle = dimension.Rotation;
                while (angle > Math.PI * .5) angle -= Math.PI;
                while (angle < -Math.PI * .5) angle += Math.PI;
                Label(dc, Screen(dimension.TextPosition), dimension.Measurement.ToString("0.#", CultureInfo.CurrentCulture), 9,
                    -angle * 180 / Math.PI, Brushes.LightSteelBlue);
            }
            dc.Pop();
        }
        private static Brush Colour(string layer)
        {
            if (layer == StairLayers.Railing) return Brushes.LightGreen;
            if (layer == StairLayers.Concrete) return Brushes.CornflowerBlue;
            if (layer == StairLayers.Finish) return Brushes.Gold;
            if (layer == StairLayers.PlanAnnotation) return Brushes.Turquoise;
            return Brushes.Gainsboro;
        }
        private void Label(DrawingContext dc, Point point, string value, double size, double angle, Brush brush)
        {
            var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.PushTransform(new RotateTransform(angle, point.X, point.Y));
            dc.DrawText(text, new Point(point.X - text.Width * .5, point.Y - text.Height * .5)); dc.Pop();
        }
    }
}
