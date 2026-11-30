using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // All route coordinates are local XY, in millimetres. Elevations are relative to the lower landing.
    internal sealed class RampPart
    {
        public RampPart(IEnumerable<Point2> path, bool sloping, IEnumerable<Point2> left, IEnumerable<Point2> right,
            IEnumerable<Point2> leftRail, IEnumerable<Point2> rightRail)
        {
            Path = path.ToArray(); Sloping = sloping;
            Boundary = Clean(left.Concat(right.Reverse())).ToArray();
            LeftRail = Clean(leftRail).ToArray(); RightRail = Clean(rightRail).ToArray();
            Length = Enumerable.Range(1, Path.Count - 1).Sum(i => (Path[i] - Path[i - 1]).Length);
        }
        public IReadOnlyList<Point2> Path { get; }
        public IReadOnlyList<Point2> Boundary { get; }
        public IReadOnlyList<Point2> LeftRail { get; }
        public IReadOnlyList<Point2> RightRail { get; }
        public bool Sloping { get; }
        public double Length { get; }
        private static IEnumerable<Point2> Clean(IEnumerable<Point2> points)
        {
            Point2? previous = null;
            foreach (Point2 point in points)
                if (!previous.HasValue || (point - previous.Value).Length > .001)
                { yield return point; previous = point; }
        }
    }

    internal sealed class RampLayout
    {
        public RampLayout(RampParameters parameters, IReadOnlyList<RampPart> parts)
        {
            Parameters = parameters; Parts = parts;
            SlopingLength = parts.Where(p => p.Sloping).Sum(p => p.Length);
        }
        public RampParameters Parameters { get; }
        public IReadOnlyList<RampPart> Parts { get; }
        public double SlopingLength { get; }
        public double ActualSlopeDenominator => SlopingLength / Parameters.Rise;
    }

    internal static class RampGeometry
    {
        private const double Margin = 100;
        private const double RailRadius = 25;
        private const double Tolerance = .001;

        public static RampLayout CreateLayout(RampParameters p, IReadOnlyList<Point2> userPath = null)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var parts = new List<RampPart>();
            if (p.LayoutType == RampLayoutType.UserPath)
                CreateUserPath(parts, p, userPath);
            else if (p.LayoutType == RampLayoutType.Straight)
            {
                Point2 direction = new Point2(1, 0);
                Point2 start = direction * p.LandingLength;
                AddStraight(parts, p, new Point2(0, 0), start, false);
                Point2 end = AddFlight(parts, p, start, direction, p.Rise * p.SlopeDenominator, false);
                AddStraight(parts, p, end, end + direction * p.LandingLength, false);
            }
            else
            {
                Point2 x = new Point2(1, 0), y = new Point2(0, 1);
                Point2 at = new Point2(0, 0);
                AddStraight(parts, p, at, at + x * p.LandingLength, false); at += x * p.LandingLength;
                at = AddFlight(parts, p, at, x, p.Rise * p.SlopeDenominator * .5, false);
                if (p.LayoutType == RampLayoutType.LShape)
                {
                    double trim = CornerTrim(p, x, y);
                    Point2 corner = at + x * trim, end = corner + y * trim;
                    AddCorridor(parts, p, new[] { at, corner, end }, false, p.LandingLength);
                    at = AddFlight(parts, p, end, y, p.Rise * p.SlopeDenominator * .5, false);
                    AddStraight(parts, p, at, at + y * p.LandingLength, false);
                }
                else
                {
                    double pitch = p.ClearWidth + p.FlightGap;
                    double half = p.ClearWidth * .5 + Margin, rail = p.ClearWidth * .5 + RailRadius;
                    Point2 end = at + y * pitch;
                    // A single flat turning platform connects both flights; its inner edge closes only the gap.
                    parts.Add(new RampPart(new[] { at, at + x * (p.LandingLength * .5),
                        end + x * (p.LandingLength * .5), end }, false,
                        new[] { at + y * half, end - y * half },
                        new[] { at - y * half, at + new Point2(p.LandingLength, -half),
                            end + new Point2(p.LandingLength, half), end + y * half },
                        new[] { at + y * rail, end - y * rail },
                        new[] { at - y * rail, at + new Point2(p.LandingLength - Margin + RailRadius, -rail),
                            end + new Point2(p.LandingLength - Margin + RailRadius, rail), end + y * rail }));
                    at = AddFlight(parts, p, end, x * -1, p.Rise * p.SlopeDenominator * .5, false);
                    AddStraight(parts, p, at, at - x * p.LandingLength, false);
                }
            }
            ValidateFootprint(parts);
            var layout = new RampLayout(p, parts.AsReadOnly());
            if (layout.ActualSlopeDenominator < p.SlopeDenominator - Tolerance)
                throw new ArgumentException("Tuyến quá ngắn sau khi trừ chiếu nghỉ. Cần ít nhất "
                    + (p.Rise * p.SlopeDenominator).ToString("0.#", CultureInfo.CurrentCulture)
                    + " mm phần dốc; giảm chênh cao hoặc kéo dài tuyến.");
            return layout;
        }

        private static void CreateUserPath(List<RampPart> parts, RampParameters p, IReadOnlyList<Point2> path)
        {
            if (path == null || path.Count < 2 || path.Count > 64)
                throw new ArgumentException("Chọn LINE hoặc polyline hở có từ 2 đến 64 đỉnh.");
            int count = path.Count - 1;
            double totalLength = Enumerable.Range(0, count).Sum(i => (path[i + 1] - path[i]).Length);
            if (!NumericValidation.IsFinite(totalLength) || totalLength > 300000)
                throw new ArgumentException("Chiều dài tuyến phải hữu hạn và không vượt 300000 mm.");
            var directions = new Point2[count];
            var trims = new double[path.Count];
            trims[0] = trims[count] = p.LandingLength;
            for (int i = 0; i < count; i++)
            {
                if ((path[i + 1] - path[i]).Length < 1)
                    throw new ArgumentException("Tuyến có đoạn ngắn hơn 1 mm hoặc đỉnh trùng nhau.");
                directions[i] = (path[i + 1] - path[i]).Normalize();
            }
            for (int i = 1; i < count; i++) trims[i] = CornerTrim(p, directions[i - 1], directions[i]);
            AddStraight(parts, p, path[0], path[0] + directions[0] * trims[0], false);
            for (int i = 0; i < count; i++)
            {
                Point2 start = path[i] + directions[i] * trims[i];
                Point2 end = path[i + 1] - directions[i] * trims[i + 1];
                double available = Dot(end - start, directions[i]);
                if (available < 100)
                    throw new ArgumentException("Đoạn " + (i + 1) + " quá ngắn để bố trí phần dốc và chiếu nghỉ ở hai đầu.");
                AddFlight(parts, p, start, directions[i], available, true);
                if (i < count - 1)
                    AddCorridor(parts, p, new[] { end, path[i + 1], path[i + 1] + directions[i + 1] * trims[i + 1] }, false, p.LandingLength);
            }
            AddStraight(parts, p, path[count] - directions[count - 1] * trims[count], path[count], false);
        }

        private static double CornerTrim(RampParameters p, Point2 incoming, Point2 outgoing)
        {
            double dot = Math.Max(-1, Math.Min(1, Dot(incoming, outgoing)));
            if (dot < Math.Cos(135 * Math.PI / 180) - 1e-9)
                throw new ArgumentException("Tuyến đổi hướng quá 135°. Tách góc quay thành các đoạn dài hơn để bố trí chiếu nghỉ.");
            return p.LandingLength * .5 + (p.LandingLength * .5 + Margin) * Math.Sqrt((1 - dot) / (1 + dot));
        }

        private static Point2 AddFlight(List<RampPart> parts, RampParameters p, Point2 start, Point2 direction, double length, bool fixedLength)
        {
            int divisions = fixedLength ? (int)Math.Ceiling((length + p.LandingLength) / (RampParameters.MaximumFlightRun + p.LandingLength))
                : (int)Math.Ceiling(length / RampParameters.MaximumFlightRun);
            double run = (length - (fixedLength ? (divisions - 1) * p.LandingLength : 0)) / divisions;
            if (run <= Tolerance) throw new ArgumentException("Không đủ chiều dài để chia vế dốc và chiếu nghỉ.");
            Point2 at = start;
            for (int i = 0; i < divisions; i++)
            {
                AddStraight(parts, p, at, at + direction * run, true); at += direction * run;
                if (i < divisions - 1)
                { AddStraight(parts, p, at, at + direction * p.LandingLength, false); at += direction * p.LandingLength; }
            }
            return at;
        }

        private static void AddStraight(List<RampPart> parts, RampParameters p, Point2 start, Point2 end, bool sloping)
        {
            AddCorridor(parts, p, new[] { start, end }, sloping, sloping ? p.ClearWidth : p.LandingLength);
        }

        private static void AddCorridor(List<RampPart> parts, RampParameters p, Point2[] path, bool sloping, double width)
        {
            Point2[] Side(double offset, double endOffset)
            {
                Point2 firstDirection = (path[1] - path[0]).Normalize();
                Point2 lastDirection = (path[path.Length - 1] - path[path.Length - 2]).Normalize();
                var points = new List<Point2> { path[0] + Normal(firstDirection) * endOffset, path[0] + Normal(firstDirection) * offset };
                for (int i = 1; i < path.Length - 1; i++)
                {
                    Point2 a = (path[i] - path[i - 1]).Normalize(), b = (path[i + 1] - path[i]).Normalize();
                    points.Add(path[i] + (Normal(a) + Normal(b)) * (offset / (1 + Dot(a, b))));
                }
                points.Add(path[path.Length - 1] + Normal(lastDirection) * offset);
                points.Add(path[path.Length - 1] + Normal(lastDirection) * endOffset);
                return points.ToArray();
            }
            parts.Add(new RampPart(path, sloping, Side(width * .5 + Margin, p.ClearWidth * .5 + Margin),
                Side(-width * .5 - Margin, -p.ClearWidth * .5 - Margin),
                Side(width * .5 + RailRadius, p.ClearWidth * .5 + RailRadius),
                Side(-width * .5 - RailRadius, -p.ClearWidth * .5 - RailRadius)));
        }

        public static DrawingModel CreatePlan(RampLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var drawing = new DrawingModel();
            RampParameters p = layout.Parameters;
            int scale = AnnotationScale(layout.Parts.SelectMany(part => part.Boundary));
            double elevation = 0;
            foreach (RampPart part in layout.Parts)
            {
                drawing.Polylines.Add(new PolylinePrimitive(part.Boundary, true, StairLayers.PlanVisible));
                if (p.DrawHandrails)
                {
                    AddRail(drawing, part.LeftRail); AddRail(drawing, part.RightRail);
                }
                Point2 first = part.Path[0], last = part.Path[part.Path.Count - 1];
                if (part.Sloping)
                {
                    Point2 direction = (last - first).Normalize(), normal = Normal(direction);
                    Point2 a = first + direction * (part.Length * .2), b = first + direction * (part.Length * .8);
                    drawing.Lines.Add(new LinePrimitive(a, b, StairLayers.PlanAnnotation));
                    double head = Math.Min(3 * scale, part.Length * .12);
                    drawing.Polylines.Add(new PolylinePrimitive(new[] { b - direction * head + normal * (head * .4), b,
                        b - direction * head - normal * (head * .4) }, false, StairLayers.PlanAnnotation));
                    double angle = ReadableAngle(direction);
                    AddText(drawing, (first + last) * .5 + normal * (4 * scale), "LÊN 1:" + Format(layout.ActualSlopeDenominator), scale, angle);
                    drawing.Dimensions.Add(new DimensionPrimitive(first, last, first - normal * (p.ClearWidth * .5 + 8 * scale),
                        Math.Atan2(direction.Y, direction.X), scale));
                    elevation += part.Length / layout.ActualSlopeDenominator;
                }
                else
                    AddText(drawing, Midpoint(part.Path), "CN " + Level(elevation), scale, 0);
            }
            if (p.DrawHandrails)
            {
                RampPart bottom = layout.Parts.First(), top = layout.Parts.Last();
                Point2 bottomDirection = (bottom.Path[1] - bottom.Path[0]).Normalize();
                Point2 topDirection = (top.Path.Last() - top.Path[top.Path.Count - 2]).Normalize();
                foreach (IReadOnlyList<Point2> side in new[] { bottom.LeftRail, bottom.RightRail })
                    AddRail(drawing, new[] { side[0] - bottomDirection * RampParameters.HandrailExtension, side[0] });
                foreach (IReadOnlyList<Point2> side in new[] { top.LeftRail, top.RightRail })
                    AddRail(drawing, new[] { side.Last(), side.Last() + topDirection * RampParameters.HandrailExtension });
            }
            RampPart firstFlight = layout.Parts.First(part => part.Sloping);
            Point2 along = (firstFlight.Path[1] - firstFlight.Path[0]).Normalize(), across = Normal(along);
            Point2 station = (firstFlight.Path[0] + firstFlight.Path[1]) * .5;
            drawing.Dimensions.Add(new DimensionPrimitive(station - across * (p.ClearWidth * .5), station + across * (p.ClearWidth * .5),
                firstFlight.Path[0] - along * (5 * scale), Math.Atan2(across.Y, across.X), scale));
            return drawing;
        }

        // Developed longitudinal section: horizontal distance follows the route, including all flat landings.
        public static DrawingModel CreateSection(RampLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var drawing = new DrawingModel();
            RampParameters p = layout.Parameters;
            int scale = StairSheetLayout.MinimumScale(layout.Parts.Sum(part => part.Length) + 2000, p.Rise + 2500);
            var surface = new List<Point2> { new Point2(0, 0) };
            double x = 0, elevation = 0;
            foreach (RampPart part in layout.Parts)
            {
                Point2 start = new Point2(x, elevation);
                x += part.Length;
                if (part.Sloping) elevation += part.Length / layout.ActualSlopeDenominator;
                Point2 end = new Point2(x, elevation);
                surface.Add(end);
                drawing.Dimensions.Add(new DimensionPrimitive(start, end, new Point2(0, -p.SlabThickness - 8 * scale), 0, scale));
                if (part.Sloping)
                    AddText(drawing, (start + end) * .5 + new Point2(0, 6 * scale), "1:" + Format(layout.ActualSlopeDenominator), scale, 0);
                else
                    AddText(drawing, (start + end) * .5 + new Point2(0, 6 * scale), Level(elevation), scale, 0);
            }
            drawing.Polylines.Add(new PolylinePrimitive(surface.Concat(surface.AsEnumerable().Reverse().Select(pt => pt + new Point2(0, -p.SlabThickness))),
                true, StairLayers.Concrete));
            drawing.Polylines.Add(new PolylinePrimitive(surface, false, StairLayers.Finish));
            // Kerb and both handrails follow the same continuous developed profile, with horizontal extensions.
            drawing.Polylines.Add(new PolylinePrimitive(surface.Select(pt => pt + new Point2(0, RampParameters.KerbHeight)), false, StairLayers.PlanVisible));
            if (p.DrawHandrails)
            {
                foreach (double height in new[] { RampParameters.LowerHandrailHeight, RampParameters.UpperHandrailHeight })
                {
                    var rail = surface.Select(pt => pt + new Point2(0, height)).ToList();
                    rail.Insert(0, rail[0] - new Point2(RampParameters.HandrailExtension, 0));
                    rail.Add(rail[rail.Count - 1] + new Point2(RampParameters.HandrailExtension, 0));
                    AddRail(drawing, rail);
                }
                for (int i = 1; i < surface.Count; i++)
                {
                    Point2 start = surface[i - 1], delta = surface[i] - start;
                    int divisions = Math.Max(1, (int)Math.Ceiling(delta.X / 1200));
                    for (int j = 0; j < divisions; j++)
                    {
                        Point2 at = start + delta * ((double)j / divisions);
                        drawing.Lines.Add(new LinePrimitive(at, at + new Point2(0, RampParameters.UpperHandrailHeight - RailRadius), StairLayers.Railing));
                    }
                }
                Point2 last = surface.Last();
                drawing.Lines.Add(new LinePrimitive(last, last + new Point2(0, RampParameters.UpperHandrailHeight - RailRadius), StairLayers.Railing));
                drawing.Dimensions.Add(new DimensionPrimitive(surface[0], surface[0] + new Point2(0, RampParameters.UpperHandrailHeight),
                    new Point2(-8 * scale, 0), Math.PI * .5, scale));
            }
            drawing.Dimensions.Add(new DimensionPrimitive(new Point2(0, 0), new Point2(x, 0), new Point2(0, -p.SlabThickness - 16 * scale), 0, scale));
            drawing.Dimensions.Add(new DimensionPrimitive(new Point2(x, 0), new Point2(x, p.Rise), new Point2(x + 10 * scale, 0), Math.PI * .5, scale));
            AddText(drawing, new Point2(x * .5, -p.SlabThickness - 24 * scale), "MẶT CẮT TRIỂN KHAI ĐƯỜNG DỐC", scale * 1.5, 0);
            return drawing;
        }

        private static void AddRail(DrawingModel drawing, IEnumerable<Point2> path)
        {
            drawing.Polylines.Add(new PolylinePrimitive(path, false, StairLayers.Railing, RailRadius * 2));
        }
        private static void AddText(DrawingModel drawing, Point2 point, string text, double scale, double angle)
        { drawing.Texts.Add(new TextPrimitive(point, text, 2 * scale, angle, StairLayers.PlanText, TextAnchor.MiddleCenter)); }
        private static int AnnotationScale(IEnumerable<Point2> points)
        {
            Point2[] a = points.ToArray();
            return StairSheetLayout.MinimumScale(a.Max(pt => pt.X) - a.Min(pt => pt.X) + 2000,
                a.Max(pt => pt.Y) - a.Min(pt => pt.Y) + 2000);
        }
        private static double ReadableAngle(Point2 direction)
        {
            double angle = Math.Atan2(direction.Y, direction.X);
            if (angle > Math.PI * .5) angle -= Math.PI;
            if (angle < -Math.PI * .5) angle += Math.PI;
            return angle;
        }
        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static Point2 Midpoint(IReadOnlyList<Point2> path)
        {
            double remaining = Enumerable.Range(1, path.Count - 1).Sum(i => (path[i] - path[i - 1]).Length) * .5;
            for (int i = 1; i < path.Count; i++)
            {
                double length = (path[i] - path[i - 1]).Length;
                if (remaining <= length) return path[i - 1] + (path[i] - path[i - 1]) * (remaining / length);
                remaining -= length;
            }
            return path.Last();
        }
        private static string Level(double value) => Math.Abs(value) < Tolerance ? "±0.000" : "+" + (value / 1000).ToString("0.000", CultureInfo.InvariantCulture);
        private static Point2 Normal(Point2 direction) => new Point2(-direction.Y, direction.X);
        private static double Dot(Point2 a, Point2 b) => a.X * b.X + a.Y * b.Y;
        private static double Cross(Point2 a, Point2 b) => a.X * b.Y - a.Y * b.X;

        private static void ValidateFootprint(IReadOnlyList<RampPart> parts)
        {
            if (parts.Count > 512) throw new ArgumentException("Tuyến vượt giới hạn 512 đoạn dốc và chiếu nghỉ.");
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<Point2> a = parts[i].Boundary;
                for (int j = 0; j < a.Count; j++)
                for (int k = j + 2; k < a.Count; k++)
                    if (Crosses(a[j], a[(j + 1) % a.Count], a[k], a[(k + 1) % a.Count]))
                        throw new ArgumentException("Chiếu nghỉ tự giao nhau; tăng khoảng cách giữa các góc tuyến.");
                for (int other = 0; other < i; other++)
                {
                    IReadOnlyList<Point2> b = parts[other].Boundary;
                    bool overlap = a.Any(point => Inside(point, b)) || b.Any(point => Inside(point, a));
                    for (int j = 0; !overlap && j < a.Count; j++)
                    for (int k = 0; !overlap && k < b.Count; k++)
                        overlap = Crosses(a[j], a[(j + 1) % a.Count], b[k], b[(k + 1) % b.Count]);
                    if (overlap) throw new ArgumentException("Đoạn " + (other + 1) + " và " + (i + 1)
                        + " chồng nhau; nới khoảng cách giữa các vế dốc hoặc sửa đường dẫn.");
                }
            }
        }
        private static bool Crosses(Point2 a, Point2 b, Point2 c, Point2 d)
        {
            Point2 ab = b - a, cd = d - c;
            if (ab.Length <= Tolerance || cd.Length <= Tolerance) return false;
            double x = Cross(ab, c - a) / ab.Length, y = Cross(ab, d - a) / ab.Length;
            double z = Cross(cd, a - c) / cd.Length, w = Cross(cd, b - c) / cd.Length;
            return Opposite(x, y) && Opposite(z, w);
        }
        private static bool Opposite(double a, double b) => (a > Tolerance && b < -Tolerance) || (a < -Tolerance && b > Tolerance);
        private static bool Inside(Point2 point, IReadOnlyList<Point2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Point2 a = polygon[j], b = polygon[i], v = b - a;
                if (Math.Abs(Cross(v, point - a)) <= Tolerance * v.Length
                    && Dot(point - a, v) >= -Tolerance && Dot(point - b, v) <= Tolerance) return false;
                if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }
    }
}
