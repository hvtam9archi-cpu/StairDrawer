using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using StairDrawer.Models;

namespace StairDrawer.UI
{
    public sealed class RampPreview : FrameworkElement
    {
        private DrawingModel _model;
        private double _zoom = 1;
        private Vector _pan;
        private Point? _drag;
        internal DrawingModel Model { get => _model; set { _model = value; _zoom = 1; _pan = new Vector(); InvalidateVisual(); } }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            double next = Math.Max(1, Math.Min(16, _zoom * (e.Delta > 0 ? 1.25 : .8)));
            Vector at = e.GetPosition(this) - new Point(ActualWidth * .5, ActualHeight * .5);
            _pan = at - (at - _pan) * (next / _zoom);
            _zoom = next;
            InvalidateVisual(); e.Handled = true;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (e.ClickCount == 2) { _zoom = 1; _pan = new Vector(); InvalidateVisual(); }
            else { _drag = e.GetPosition(this); CaptureMouse(); Cursor = Cursors.SizeAll; }
            e.Handled = true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
            Point at = e.GetPosition(this); _pan += at - _drag.Value; _drag = at;
            InvalidateVisual(); e.Handled = true;
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e); _drag = null; ReleaseMouseCapture(); Cursor = null;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e)
        { base.OnLostMouseCapture(e); _drag = null; Cursor = null; }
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
                .Concat(_model.Circles.SelectMany(c => new[] { c.Center - new Point2(c.Radius, c.Radius), c.Center + new Point2(c.Radius, c.Radius) }))
                .Concat(_model.Dimensions.SelectMany(d => new[] { d.First, d.Second, d.Start, d.End, d.TextPosition }))
                .Concat(_model.Leaders.SelectMany(l => new[] { l.Target, l.Knee, l.TextPosition,
                    l.TextPosition + new Point2(l.Text.Split('\n').Max(s => s.Length) * l.Height * .65,
                        l.Text.Split('\n').Length * l.Height * 1.4) })).ToArray();
            if (points.Length == 0) return;
            double minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
            double scale = Math.Min((ActualWidth - 60) / Math.Max(1, maxX - minX), (ActualHeight - 60) / Math.Max(1, maxY - minY));
            // Account for the minimum screen text size as well as model-space text extents.
            for (int pass = 0; pass < 8 && _model.Leaders.Count > 0; pass++)
            {
                maxX = Math.Max(points.Max(p => p.X), _model.Leaders.Max(l => l.TextPosition.X
                    + l.Text.Split('\n').Max(s => s.Length) * Math.Max(l.Height, 5 / scale) * .8));
                maxY = Math.Max(points.Max(p => p.Y), _model.Leaders.Max(l => l.TextPosition.Y
                    + l.Text.Split('\n').Length * Math.Max(l.Height, 5 / scale) * 1.4));
                scale = Math.Min((ActualWidth - 60) / Math.Max(1, maxX - minX), (ActualHeight - 60) / Math.Max(1, maxY - minY));
            }
            scale *= _zoom;
            double xOffset = (ActualWidth - (maxX - minX) * scale) * .5 + _pan.X;
            double yOffset = (ActualHeight - (maxY - minY) * scale) * .5 + _pan.Y;
            Point Screen(Point2 p) => new Point(xOffset + (p.X - minX) * scale, yOffset + (maxY - p.Y) * scale);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            void Polyline(PolylinePrimitive poly, bool mask = false)
            {
                var vertices = poly.FlattenedVertices();
                var path = new StreamGeometry();
                using (StreamGeometryContext context = path.Open())
                {
                    context.BeginFigure(Screen(vertices[0]), poly.Closed, poly.Closed);
                    context.PolyLineTo(vertices.Skip(1).Select(Screen).ToArray(), true, false);
                }
                Brush fill = mask || poly.OccludesBackground && poly.Closed && poly.LayerName == StairLayers.Railing
                    ? new SolidColorBrush(Color.FromRgb(26, 28, 33))
                    : poly.LayerName == StairLayers.RampMortar ? new SolidColorBrush(Color.FromRgb(78, 82, 85))
                    : poly.LayerName == StairLayers.RampStone ? new SolidColorBrush(Color.FromRgb(105, 88, 65))
                    : poly.LayerName == StairLayers.RampSlopeFill ? new SolidColorBrush(Color.FromRgb(75, 67, 52))
                    : poly.LayerName == StairLayers.Concrete || poly.LayerName == StairLayers.RampKerbCut
                        ? new SolidColorBrush(Color.FromRgb(30, 58, 90)) : null;
                dc.DrawGeometry(fill, mask ? null : new Pen(Colour(poly.LayerName),
                    poly.LayerName == StairLayers.RampGrooves ? .65 : Math.Max(1, poly.GlobalWidth * scale)), path);
            }
            foreach (PolylinePrimitive poly in _model.Polylines.Where(p => !p.DrawOnTop)) Polyline(poly);
            foreach (LinePrimitive line in _model.Lines) dc.DrawLine(new Pen(Colour(line.LayerName), 1), Screen(line.Start), Screen(line.End));
            foreach (PolylinePrimitive poly in _model.Polylines.Where(p => p.DrawOnTop && !p.OccludesBackground)) Polyline(poly);
            foreach (WipeoutPrimitive mask in _model.Wipeouts.Where(m => m.LayerName != StairLayers.Railing))
                Polyline(new PolylinePrimitive(mask.Boundary, true, mask.LayerName), true);
            foreach (PolylinePrimitive poly in _model.Polylines.Where(p => p.DrawOnTop && p.OccludesBackground)) Polyline(poly);
            foreach (CirclePrimitive circle in _model.Circles)
                dc.DrawEllipse(null, new Pen(Colour(circle.LayerName), 1), Screen(circle.Center), circle.Radius * scale, circle.Radius * scale);
            foreach (TextPrimitive text in _model.Texts)
                Label(dc, Screen(text.Position), text.Text, Math.Max(8, Math.Min(14, text.Height * scale)), -text.Rotation * 180 / Math.PI, Colour(text.LayerName));
            foreach (DimensionPrimitive dimension in _model.Dimensions)
            {
                Point a = Screen(dimension.Start), b = Screen(dimension.End);
                var pen = new Pen(Brushes.CornflowerBlue, .8);
                void Extension(Point at, Point witness)
                {
                    Vector delta = witness - at;
                    if (delta.Length < .01) return;
                    Vector direction = delta / delta.Length;
                    dc.DrawLine(pen, at + direction * Math.Min(delta.Length, 6 * dimension.Scale * scale),
                        at - direction * dimension.Scale * scale);
                }
                Extension(a, Screen(dimension.First));
                Extension(b, Screen(dimension.Second));
                dc.DrawLine(pen, a, b);
                foreach (Point at in new[] { a, b }) dc.DrawLine(pen, at - new Vector(2, -2), at + new Vector(2, -2));
                double angle = dimension.Rotation;
                while (angle > Math.PI * .5) angle -= Math.PI;
                while (angle < -Math.PI * .5) angle += Math.PI;
                string value = dimension.TextPrefix + dimension.Measurement.ToString("0.#", CultureInfo.CurrentCulture);
                double fontSize = Math.Max(6, Math.Min(13, 2 * dimension.Scale * scale));
                Label(dc, Screen(dimension.TextPosition), value, fontSize,
                    -angle * 180 / Math.PI, Brushes.LightSteelBlue);
            }
            foreach (LeaderPrimitive leader in _model.Leaders)
            {
                var pen = new Pen(Brushes.Gainsboro, .8);
                dc.DrawLine(pen, Screen(leader.Target), Screen(leader.Knee));
                dc.DrawLine(pen, Screen(leader.Knee), Screen(leader.TextPosition));
                Point2 direction = (leader.Knee - leader.Target).Normalize();
                Point2 side = new Point2(-direction.Y, direction.X), back = leader.Target + direction * leader.Height * .7;
                var arrow = new StreamGeometry();
                using (var context = arrow.Open())
                {
                    context.BeginFigure(Screen(leader.Target), true, true);
                    context.LineTo(Screen(back + side * leader.Height * .22), true, false);
                    context.LineTo(Screen(back - side * leader.Height * .22), true, false);
                }
                dc.DrawGeometry(Brushes.Gainsboro, null, arrow);
                var note = new FormattedText(leader.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), Math.Max(5, Math.Min(14, leader.Height * scale)), Brushes.Gainsboro,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                Point textAt = Screen(leader.TextPosition);
                dc.DrawText(note, new Point(textAt.X, textAt.Y - note.Height - 2));
            }
            dc.Pop();
        }
        private static Brush Colour(string layer)
        {
            if (layer == StairLayers.RampGrooves) return Brushes.DimGray;
            if (layer == StairLayers.RampKerb) return Brushes.LightSlateGray;
            if (layer == StairLayers.RampKerbCut) return Brushes.CornflowerBlue;
            if (layer == StairLayers.RampMortar) return Brushes.LightSlateGray;
            if (layer == StairLayers.RampStone) return Brushes.BurlyWood;
            if (layer == StairLayers.RampSlopeFill) return Brushes.Tan;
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
