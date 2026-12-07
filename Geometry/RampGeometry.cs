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
            LeftEdge = Clean(left).ToArray(); RightEdge = Clean(right).ToArray();
            Boundary = Clean(LeftEdge.Concat(RightEdge.Reverse())).ToArray();
            LeftRail = Clean(leftRail).ToArray(); RightRail = Clean(rightRail).ToArray();
            Length = Enumerable.Range(1, Path.Count - 1).Sum(i => (Path[i] - Path[i - 1]).Length);
        }
        public IReadOnlyList<Point2> Path { get; }
        public IReadOnlyList<Point2> Boundary { get; }
        public IReadOnlyList<Point2> LeftEdge { get; }
        public IReadOnlyList<Point2> RightEdge { get; }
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
        private const double RailRadius = RampParameters.HandrailDiameter * .5;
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
                AddStraight(parts, p, new Point2(0, 0), start, false, true);
                Point2 end = AddFlight(parts, p, start, direction, p.Rise * p.SlopeDenominator, false);
                AddStraight(parts, p, end, end + direction * p.LandingLength, false, false, true);
            }
            else
            {
                Point2 x = new Point2(1, 0), y = new Point2(0, 1);
                Point2 at = new Point2(0, 0);
                AddStraight(parts, p, at, at + x * p.LandingLength, false, true); at += x * p.LandingLength;
                at = AddFlight(parts, p, at, x, p.Rise * p.SlopeDenominator * .5, false);
                if (p.LayoutType == RampLayoutType.LShape)
                {
                    double trim = SquareLandingTrim(p);
                    Point2 corner = at + x * trim, end = corner + y * trim;
                    AddCorridor(parts, p, new[] { at, corner, end }, false, p.LandingLength);
                    at = AddFlight(parts, p, end, y, p.Rise * p.SlopeDenominator * .5, false);
                    AddStraight(parts, p, at, at + y * p.LandingLength, false, false, true);
                }
                else
                {
                    double pitch = p.FlightPitch;
                    double half = p.ClearWidth * .5 + p.SideMargin, rail = p.ClearWidth * .5 + RailRadius;
                    Point2 end = at + y * pitch;
                    // A single flat turning platform connects both flights; its inner edge closes only the gap.
                    parts.Add(new RampPart(new[] { at, at + x * (p.LandingLength * .5),
                        end + x * (p.LandingLength * .5), end }, false,
                        new[] { at + y * half, end - y * half },
                        new[] { at - y * half, at + new Point2(p.LandingLength + p.SideMargin, -half),
                            end + new Point2(p.LandingLength + p.SideMargin, half), end + y * half },
                        new[] { at + y * rail, end - y * rail },
                        new[] { at - y * rail, at + new Point2(p.LandingLength + RailRadius, -rail),
                            end + new Point2(p.LandingLength + RailRadius, rail), end + y * rail }));
                    at = AddFlight(parts, p, end, x * -1, p.Rise * p.SlopeDenominator * .5, false);
                    AddStraight(parts, p, at, at - x * p.LandingLength, false, false, true);
                }
            }
            ValidateFootprint(parts);
            // A fixed existing route determines its rise after all flat landings have been reserved.
            // Never stretch the input route or silently change the requested 1:12 slope.
            if (p.LayoutType == RampLayoutType.UserPath)
                p = p.WithRise(parts.Where(part => part.Sloping).Sum(part => part.Length) / RampParameters.FixedSlopeDenominator);
            var layout = new RampLayout(p, parts.AsReadOnly());
            if (Math.Abs(layout.ActualSlopeDenominator - RampParameters.FixedSlopeDenominator) > 1e-7)
                throw new ArgumentException("Không thể giữ độ dốc cố định 1:12 trên tuyến này.");
            return layout;
        }

        private static void CreateUserPath(List<RampPart> parts, RampParameters p, IReadOnlyList<Point2> path)
        {
            if (path == null || path.Count < 2 || path.Count > 64)
                throw new ArgumentException("Chọn LINE hoặc polyline hở có từ 2 đến 64 đỉnh.");
            // Redundant collinear vertices are not changes of direction and must not create false landings.
            var clean = new List<Point2>();
            foreach (Point2 point in path)
            {
                if (!NumericValidation.IsFinite(point.X) || !NumericValidation.IsFinite(point.Y))
                    throw new ArgumentException("Tọa độ tuyến phải hữu hạn.");
                if (clean.Count > 0 && (point - clean.Last()).Length < 1)
                    throw new ArgumentException("Tuyến có đoạn ngắn hơn 1 mm hoặc đỉnh trùng nhau.");
                while (clean.Count >= 2)
                {
                    Point2 a = (clean.Last() - clean[clean.Count - 2]).Normalize(), b = (point - clean.Last()).Normalize();
                    if (Dot(a, b) < 1 - 1e-10) break;
                    clean.RemoveAt(clean.Count - 1);
                }
                clean.Add(point);
            }
            path = clean;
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
            for (int i = 1; i < count; i++)
                trims[i] = count == 2 && Math.Abs(Dot(directions[0], directions[1])) < 1e-9
                    ? SquareLandingTrim(p) : CornerTrim(p, directions[i - 1], directions[i]);
            AddStraight(parts, p, path[0], path[0] + directions[0] * trims[0], false, true);
            for (int i = 0; i < count; i++)
            {
                Point2 start = path[i] + directions[i] * trims[i];
                Point2 end = path[i + 1] - directions[i] * trims[i + 1];
                double available = Dot(end - start, directions[i]);
                if (available < 100)
                    throw new ArgumentException("Đoạn " + (i + 1) + " quá ngắn để bố trí phần dốc và chiếu nghỉ ở hai đầu.");
                AddFlight(parts, p, start, directions[i], available, true);
                // A short orthogonal connector between parallel return flights belongs entirely to
                // one U-turn landing. It must not be treated as a third inclined flight.
                if (i + 2 < count && (path[i + 2] - path[i + 1]).Length - trims[i + 1] - trims[i + 2] < 100
                    && Dot(directions[i], directions[i + 2]) < -1 + 1e-9
                    && Math.Abs(Dot(directions[i], directions[i + 1])) < 1e-9)
                {
                    Point2 nextStart = path[i + 2] + directions[i + 2] * trims[i + 2];
                    double pitch = (path[i + 2] - path[i + 1]).Length;
                    if (pitch < p.ClearWidth + 2 * p.SideMargin - Tolerance)
                        throw new ArgumentException("Hai vế tuyến chữ U quá gần nhau; khoảng cách tim phải ≥ bề rộng thông thủy + "
                            + Format(2 * p.SideMargin) + " mm để đủ hai dải gờ / lan can.");
                    AddPathUTurn(parts, p, new[] { end, path[i + 1], path[i + 2], nextStart },
                        directions[i], directions[i + 1], trims[i + 1] + p.ClearWidth * .5);
                    i++; // The connector has been consumed by the flat platform.
                    continue;
                }
                if (i < count - 1)
                    AddCorridor(parts, p, new[] { end, path[i + 1], path[i + 1] + directions[i + 1] * trims[i + 1] }, false, p.LandingLength);
            }
            AddStraight(parts, p, path[count] - directions[count - 1] * trims[count], path[count], false, false, true);
        }

        private static void AddPathUTurn(List<RampPart> parts, RampParameters p, Point2[] path,
            Point2 along, Point2 across, double depth)
        {
            Point2 a = path.First(), b = path.Last();
            double half = p.ClearWidth * .5 + p.SideMargin, rail = p.ClearWidth * .5 + RailRadius;
            Point2[] Inside(double offset) => new[] { a + across * offset, b - across * offset };
            Point2[] Outside(double offset, double far) => new[] { a - across * offset,
                a + along * far - across * offset, b + along * far + across * offset, b + across * offset };
            bool leftTurn = Cross(along, across) > 0;
            parts.Add(new RampPart(path, false,
                leftTurn ? Inside(half) : Outside(half, depth + p.SideMargin),
                leftTurn ? Outside(half, depth + p.SideMargin) : Inside(half),
                leftTurn ? Inside(rail) : Outside(rail, depth + RailRadius),
                leftTurn ? Outside(rail, depth + RailRadius) : Inside(rail)));
        }

        // At a right angle, cut each leg at the edge of the same square deck.
        private static double SquareLandingTrim(RampParameters p) => p.LandingLength * .5 + p.SideMargin;

        private static double CornerTrim(RampParameters p, Point2 incoming, Point2 outgoing)
        {
            double dot = Math.Max(-1, Math.Min(1, Dot(incoming, outgoing)));
            if (dot < Math.Cos(135 * Math.PI / 180) - 1e-9)
                throw new ArgumentException("Tuyến đổi hướng quá 135°. Tách góc quay thành các đoạn dài hơn để bố trí chiếu nghỉ.");
            return p.LandingLength * .5 + (p.LandingLength * .5 + p.SideMargin) * Math.Sqrt((1 - dot) / (1 + dot));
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

        private static void AddStraight(List<RampPart> parts, RampParameters p, Point2 start, Point2 end, bool sloping,
            bool openStart = false, bool openEnd = false)
        {
            AddCorridor(parts, p, new[] { start, end }, sloping, sloping ? p.ClearWidth : p.LandingLength, openStart, openEnd);
        }

        private static void AddCorridor(List<RampPart> parts, RampParameters p, Point2[] path, bool sloping, double width,
            bool openStart = false, bool openEnd = false)
        {
            Point2[] Side(double offset, double endOffset)
            {
                Point2 firstDirection = (path[1] - path[0]).Normalize();
                Point2 lastDirection = (path[path.Length - 1] - path[path.Length - 2]).Normalize();
                var points = new List<Point2> { path[0] + Normal(firstDirection) * (openStart ? offset : endOffset), path[0] + Normal(firstDirection) * offset };
                for (int i = 1; i < path.Length - 1; i++)
                {
                    Point2 a = (path[i] - path[i - 1]).Normalize(), b = (path[i + 1] - path[i]).Normalize();
                    points.Add(path[i] + (Normal(a) + Normal(b)) * (offset / (1 + Dot(a, b))));
                }
                points.Add(path[path.Length - 1] + Normal(lastDirection) * offset);
                points.Add(path[path.Length - 1] + Normal(lastDirection) * (openEnd ? offset : endOffset));
                return points.ToArray();
            }
            parts.Add(new RampPart(path, sloping, Side(width * .5 + p.SideMargin, p.ClearWidth * .5 + p.SideMargin),
                Side(-width * .5 - p.SideMargin, -p.ClearWidth * .5 - p.SideMargin),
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
                Point2 first = part.Path[0], last = part.Path[part.Path.Count - 1];
                if (part.Sloping)
                {
                    Point2 direction = (last - first).Normalize(), normal = Normal(direction);
                    double angle = ReadableAngle(direction);
                    double textHeight = Math.Min(160, Math.Min(p.ClearWidth * .12, part.Length * .025));
                    Point2 captionAt = (first + last) * .5 + normal * (p.ClearWidth * .2);
                    string caption = "RAM DỐC i=" + Format(100 / layout.ActualSlopeDenominator) + "%";
                    drawing.Texts.Add(new TextPrimitive(captionAt, caption, textHeight, angle,
                        StairLayers.PlanText, TextAnchor.MiddleCenter));
                    RampPlanMarkings.AddGrooves(drawing, part, p.HasKerb ? (double?)p.ClearWidth : null);
                    RampPlanMarkings.MaskLabel(drawing, captionAt, textHeight, angle, caption.Length);
                    elevation += part.Length / layout.ActualSlopeDenominator;
                }
                else
                {
                    Point2 label = Midpoint(part.Path, out Point2 tangent) + Normal(tangent) * (p.ClearWidth * .2);
                    if (part.Path.Count == 3)
                    {
                        Point2 incoming = (part.Path[1] - part.Path[0]).Normalize();
                        Point2 outgoing = (part.Path[2] - part.Path[1]).Normalize();
                        // At an L-turn, moving normal to only one leg would put the label on the other leg.
                        label = part.Path[1] + (Normal(incoming) + Normal(outgoing))
                            * (p.ClearWidth * .2 / (1 + Dot(incoming, outgoing)));
                    }
                    drawing.Texts.Add(new TextPrimitive(label, "CN " + Level(elevation), Math.Min(2 * scale, p.ClearWidth * .065),
                        0, StairLayers.PlanText, TextAnchor.MiddleCenter));
                }
            }
            RampPlanMarkings.AddDirection(drawing, layout);
            if (p.DrawHandrails)
            {
                RampRailingGeometry.AddPlanRails(drawing, layout);
            }
            Point2[] footprint = layout.Parts.SelectMany(part => part.Boundary).ToArray();
            RampPlanDimensions.Add(drawing, layout, footprint, scale);
            double minX = footprint.Min(point => point.X), maxX = footprint.Max(point => point.X), minY = footprint.Min(point => point.Y);
            double lowDim = drawing.Dimensions.Min(dim => Math.Min(dim.Start.Y, dim.End.Y));
            drawing.Texts.Add(new TextPrimitive(new Point2((minX + maxX) * .5, Math.Min(minY, lowDim) - 9 * scale),
                "RÃNH CHỐNG TRƯỢT HÌNH MŨI TÊN · NÉT QUY ƯỚC a=" + Format(RampParameters.GrooveMarkPitch), Math.Min(2 * scale, (maxX - minX) / 70),
                0, StairLayers.PlanText, TextAnchor.MiddleCenter));
            Point2 gripTarget = drawing.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Handrail)
                .SelectMany(poly => poly.Vertices).OrderByDescending(point => point.Y).ThenBy(point => point.X).First();
            double maxY = Math.Max(footprint.Max(point => point.Y), drawing.Dimensions.Max(dim => Math.Max(dim.Start.Y, dim.End.Y)));
            drawing.Leaders.Add(new LeaderPrimitive(gripTarget, new Point2(minX, maxY + 11 * scale),
                new Point2(minX + 6 * scale, maxY + 11 * scale),
                "LAN CAN INOX 304 · TAY VỊN Ø40×1.5\nTRỤ TRÒN Ø50×2; THANH NGANG Ø20×1.5\nHAI TẦNG 700/900 TRÙNG HÌNH CHIẾU BẰNG"
                + (p.HasKerb ? "\nGỜ BTCT 150×100 / TRỤ ĐẶT TRÊN GỜ" : "\nKHÔNG GỜ / TRỤ ĐẶT TRÊN MẶT DỐC"), 2 * scale));
            return drawing;
        }

        // Developed longitudinal section: horizontal distance follows the route, including all flat landings.
        public static DrawingModel CreateSection(RampLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var drawing = new DrawingModel();
            RampParameters p = layout.Parameters;
            int scale = StairSheetLayout.MinimumScale(layout.Parts.Sum(part => part.Length) + 2000, p.Rise + 2500);
            RampRailingSide railing = RampRailingSide.Create(layout, false);
            var surface = railing.Surface.ToList();
            Point2 first = surface[0], last = surface.Last();
            double baseTop = RampFloorAssembly.BaseTop(p, surface), baseBottom = baseTop - p.SlabThickness;
            double spacing = 8 * scale;
            var bays = railing.Bays;
            var runs = new List<Point2> { surface[0] };
            for (int i = 1; i < surface.Count; i++)
            {
                while (runs.Count >= 2)
                {
                    Point2 a = runs.Last() - runs[runs.Count - 2], b = surface[i] - runs.Last();
                    if (Math.Abs(a.Y / a.X - b.Y / b.X) > 1e-8) break;
                    runs.RemoveAt(runs.Count - 1);
                }
                runs.Add(surface[i]);
            }
            var rises = new List<(Point2 Lower, Point2 Upper)>();
            for (int i = 1; i < runs.Count; i++)
            {
                Point2 start = runs[i - 1], end = runs[i];
                // The longitudinal chain follows the real break stations, with clear space below the slab.
                SectionHorizontal(drawing, start, end, baseBottom - spacing, scale);
                if (end.Y - start.Y > Tolerance) rises.Add((start, end));
                AddText(drawing, (start + end) * .5 + new Point2(0, RampParameters.UpperHandrailHeight + 6 * scale),
                    Math.Abs(end.Y - start.Y) > .001 ? "1:" + Format((end.X - start.X) / (end.Y - start.Y)) : Level(end.Y), scale, 0);
            }
            RampFloorAssembly.AddLongitudinal(drawing, p, surface, !p.HasKerb);
            // Kerb and both handrails follow the same continuous developed profile, with horizontal extensions.
            RampRailingGeometry.AddSectionKerb(drawing, surface, p.HasKerb, p.FinishBuildUp);
            RampRailingGeometry.AddSectionRails(drawing, surface, bays, p.HasKerb);

            SectionHorizontal(drawing, first, last, baseBottom - 2 * spacing, scale);

            var upper = new Point2(0, RampParameters.UpperHandrailHeight);
            var extension = new Point2(RampParameters.HandrailExtension, 0);
            // Use the same offset from each landing's handrail. An absolute row would detach the low-end DIM.
            double railOffset = 6 * scale;
            SectionHorizontal(drawing, first + upper - extension, first + upper, first.Y + upper.Y + railOffset, scale);
            SectionHorizontal(drawing, last + upper, last + upper + extension, last.Y + upper.Y + railOffset, scale);
            // A representative pair of actual post axes; the full set of rail members remains visible below.
            RampRailingBay bay = bays.First();
            SectionHorizontal(drawing, bay.First + upper, bay.Last + upper,
                Math.Max(bay.First.Y, bay.Last.Y) + upper.Y + railOffset + spacing, scale, "a=");

            double leftRailEdge = first.X - extension.X - RampParameters.HandrailBendRadius - RailRadius;
            SectionVertical(drawing, first, first + new Point2(0, RampParameters.LowerHandrailHeight), leftRailEdge - spacing, scale);
            SectionVertical(drawing, first, first + upper, leftRailEdge - 2 * spacing, scale);
            double nearLeft = first.X - spacing;
            SectionVertical(drawing, new Point2(first.X, baseBottom), new Point2(first.X, baseTop), nearLeft, scale);
            if (p.HasKerb)
                SectionVertical(drawing, first, first + new Point2(0, RampParameters.KerbHeight), nearLeft, scale);
            else
            {
                double lowBarStation = (bay.First.X + bay.Last.X) * .5;
                var at = new Point2(lowBarStation, bay.SurfaceAt(lowBarStation));
                SectionVertical(drawing, at, at + new Point2(0, bay.RailBottom(0)), nearLeft, scale);
            }

            double riseColumn = last.X + 2 * spacing;
            if (rises.Count > 1)
                foreach (var rise in rises)
                    SectionVertical(drawing, rise.Lower, rise.Upper, riseColumn, scale);
            SectionVertical(drawing, first, last,
                rises.Count > 1 ? riseColumn + spacing : riseColumn, scale);

            AddText(drawing, new Point2((first.X + last.X) * .5, baseBottom - 3 * spacing), "MẶT CẮT TRIỂN KHAI DỌC LAN CAN PHẢI", scale * 1.5, 0);
            AddText(drawing, new Point2((first.X + last.X) * .5, baseBottom - 4 * spacing),
                "LAN CAN INOX 304 · TRỤ Ø50×2 / a≤1200 · THANH NGANG Ø20×1.5", scale, 0);
            RampMaterialNotes.AddSection(drawing, surface, scale * 2, bays, p, sectionDimensionSpacing: spacing);
            return drawing;
        }

        private static void SectionHorizontal(DrawingModel drawing, Point2 first, Point2 second, double row, int scale, string prefix = "")
            => drawing.Dimensions.Add(new DimensionPrimitive(first, second, new Point2(first.X, row), 0, scale, prefix));

        private static void SectionVertical(DrawingModel drawing, Point2 first, Point2 second, double column, int scale)
            => drawing.Dimensions.Add(new DimensionPrimitive(first, second, new Point2(column, first.Y), Math.PI * .5, scale));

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
        private static Point2 Midpoint(IReadOnlyList<Point2> path) => Midpoint(path, out _);
        private static Point2 Midpoint(IReadOnlyList<Point2> path, out Point2 tangent)
        {
            tangent = (path[1] - path[0]).Normalize();
            double remaining = Enumerable.Range(1, path.Count - 1).Sum(i => (path[i] - path[i - 1]).Length) * .5;
            for (int i = 1; i < path.Count; i++)
            {
                double length = (path[i] - path[i - 1]).Length;
                tangent = (path[i] - path[i - 1]) / length;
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
