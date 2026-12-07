using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampRailingGeometry
    {
        private const double Radius = RampParameters.HandrailDiameter * .5;

        internal static void AddSectionKerb(DrawingModel drawing, IReadOnlyList<Point2> surface, bool hasKerb, double finishDepth = 0)
        {
            if (!hasKerb) return;
            drawing.Polylines.Add(new PolylinePrimitive(RampFloorAssembly.AtDepth(surface, finishDepth).Concat(surface.Reverse()
                .Select(point => point + new Point2(0, RampParameters.KerbHeight))), true, StairLayers.RampKerbCut));
        }

        public static void AddPlanRails(DrawingModel drawing, RampLayout layout)
        {
            foreach (bool left in new[] { true, false })
            {
                RampRailingSide side = RampRailingSide.Create(layout, left);
                if (layout.Parameters.HasKerb)
                {
                    PolylinePrimitive kerb = TubeOutline(side.Path, RampParameters.KerbWidth);
                    drawing.Polylines.Add(new PolylinePrimitive(kerb.Vertices, true, StairLayers.RampKerb));
                }
                var bays = side.Bays;
                foreach (RampRailingBay bay in bays)
                {
                    double from = bay.First.X + RampParameters.PostWidth * .5, to = bay.Last.X - RampParameters.PostWidth * .5;
                    var path = new List<Point2> { side.At(from) };
                    for (int i = 1; i < side.Surface.Count - 1; i++)
                        if (side.Surface[i].X > from && side.Surface[i].X < to) path.Add(side.Path[i]);
                    path.Add(side.At(to));
                    // All six bars have the same top projection; draw the highest visible tube once.
                    drawing.Polylines.Add(TubeOutline(path, RampParameters.InfillWidth));
                }
                foreach (Point2 at in bays.Select(bay => bay.First).Concat(new[] { bays.Last().Last }))
                {
                    Point2 center = side.At(at.X);
                    drawing.Polylines.Add(TubeOutline(new[] { center, side.GripAt(at.X) }, 8, RailingMemberType.Bracket));
                    drawing.Polylines.Add(RoundOutline(center, RampParameters.BaseDiameter, RailingMemberType.BasePlate));
                    drawing.Polylines.Add(RoundOutline(center, RampParameters.PostWidth, RailingMemberType.Post));
                }
                drawing.Polylines.Add(PlanHandrail(side.GripPath));
            }
        }

        internal static PolylinePrimitive PlanHandrail(IReadOnlyList<Point2> path)
        {
            var grip = path.ToList();
            Point2 first = (grip[1] - grip[0]).Normalize(), last = (grip.Last() - grip[grip.Count - 2]).Normalize();
            double extension = RampParameters.HandrailExtension + RampParameters.HandrailBendRadius;
            grip.Insert(0, grip[0] - first * extension); grip.Add(grip.Last() + last * extension);
            PolylinePrimitive outline = TubeOutline(grip, RampParameters.HandrailDiameter, RailingMemberType.Handrail);
            var bulges = new double[outline.Vertices.Count];
            bulges[grip.Count - 1] = bulges[bulges.Length - 1] = -1;
            return new PolylinePrimitive(outline.Vertices, true, StairLayers.Railing,
                drawOnTop: true, occludesBackground: true, railingMember: RailingMemberType.Handrail, bulges: bulges);
        }
        public static void AddSectionRails(DrawingModel drawing, IReadOnlyList<Point2> surface,
            IReadOnlyList<RampRailingBay> sourceBays = null, bool hasKerb = true)
        {
            IReadOnlyList<PolylinePrimitive> handrails = SectionHandrails(surface);
            IReadOnlyList<RampRailingBay> bays = sourceBays ?? CreateBays(surface, hasKerb: hasKerb);
            double lift = hasKerb ? RampParameters.KerbHeight : 0;
            foreach (RampRailingBay bay in bays)
                // Work one bay at a time so long ramps keep linear cost in the number of bays.
                RailingOutlineGeometry.Append(drawing, bay.Members(), false);
            foreach (Point2 at in bays.Select(bay => bay.First).Concat(new[] { bays.Last().Last }))
            {
                double left = at.X - RampParameters.PostWidth * .5, right = at.X + RampParameters.PostWidth * .5;
                var foot = new List<Point2> { new Point2(left, SurfaceAt(surface, left) + lift) };
                foot.AddRange(surface.Where(point => point.X > left + 1e-7 && point.X < right - 1e-7).Select(point => point + new Point2(0, lift)));
                foot.Add(new Point2(right, SurfaceAt(surface, right) + lift));
                foot.Add(new Point2(right, LowerEnvelope(handrails[1], right)));
                foot.Add(new Point2(left, LowerEnvelope(handrails[1], left)));
                drawing.Polylines.Add(new PolylinePrimitive(foot, true, StairLayers.Railing,
                    drawOnTop: true, railingMember: RailingMemberType.Post));
                double baseLeft = at.X - RampParameters.BaseDiameter * .5, baseRight = at.X + RampParameters.BaseDiameter * .5;
                var bottom = new List<Point2> { new Point2(baseLeft, SurfaceAt(surface, baseLeft) + lift) };
                bottom.AddRange(surface.Where(point => point.X > baseLeft + 1e-7 && point.X < baseRight - 1e-7).Select(point => point + new Point2(0, lift)));
                bottom.Add(new Point2(baseRight, SurfaceAt(surface, baseRight) + lift));
                drawing.Polylines.Add(new PolylinePrimitive(bottom.Concat(bottom.AsEnumerable().Reverse()
                    .Select(point => point + new Point2(0, RampParameters.BaseThickness))), true, StairLayers.Railing,
                    drawOnTop: true, railingMember: RailingMemberType.BasePlate));
                foreach (PolylinePrimitive handrail in handrails)
                {
                    double top = LowerEnvelope(handrail, at.X);
                    drawing.Polylines.Add(TubeOutline(new[] { new Point2(at.X, top - 20), new Point2(at.X, top) },
                        8, RailingMemberType.Bracket));
                }
            }
            foreach (PolylinePrimitive handrail in handrails)
            {
                // The two grasping rails are in front of the infill in the developed view.
                drawing.Wipeouts.Add(new WipeoutPrimitive(handrail.FlattenedVertices(), StairLayers.Railing));
                drawing.Polylines.Add(handrail);
            }
        }

        internal static IReadOnlyList<PolylinePrimitive> SectionHandrails(IReadOnlyList<Point2> surface)
        {
            var result = new List<PolylinePrimitive>();
            foreach (double height in new[] { RampParameters.LowerHandrailHeight, RampParameters.UpperHandrailHeight })
            {
                // Offset the upper envelope inward by the actual radius. The outer surface stays at
                // exactly 700/900 vertically above the finish, including on the 1:12 incline.
                var top = surface.Select(point => point + new Point2(0, height)).ToList();
                top.Insert(0, top[0] - new Point2(RampParameters.HandrailExtension, 0));
                top.Add(top.Last() + new Point2(RampParameters.HandrailExtension, 0));
                var rail = Offset(top, -Radius).ToList();
                // Two manufactured rails meet at the midpoints of the U bends (R100), without free ends.
                // Each bent rail remains one closed zero-width outline, never a collection of short entities.
                bool upper = height == RampParameters.UpperHandrailHeight;
                double bend = RampParameters.HandrailBendRadius, sign = upper ? 1 : -1;
                Point2 begin = rail[0], end = rail.Last();
                Point2 leftCenter = begin - new Point2(0, sign * bend), rightCenter = end - new Point2(0, sign * bend);
                double plus = bend + sign * Radius, minus = bend - sign * Radius;
                var vertices = new List<Point2> { leftCenter - new Point2(plus, 0) };
                vertices.AddRange(Offset(rail, Radius));
                vertices.Add(rightCenter + new Point2(plus, 0));
                vertices.Add(rightCenter + new Point2(minus, 0));
                vertices.AddRange(Offset(rail, -Radius).Reverse());
                vertices.Add(leftCenter - new Point2(minus, 0));
                // Exact quarter-circle arcs. Both manufactured members meet at identical U midpoints.
                double quarter = Math.Tan(Math.PI / 8);
                var bulges = new double[vertices.Count];
                bulges[0] = bulges[rail.Count] = -sign * quarter;
                bulges[rail.Count + 2] = bulges[vertices.Count - 2] = sign * quarter;
                result.Add(new PolylinePrimitive(vertices, true, StairLayers.Railing,
                    drawOnTop: true, occludesBackground: true, railingMember: RailingMemberType.Handrail, bulges: bulges));
            }
            return result.AsReadOnly();
        }

        internal static IReadOnlyList<RampRailingBay> CreateBays(IReadOnlyList<Point2> surface,
            IReadOnlyList<double> corners = null, bool hasKerb = true)
        {
            if (surface == null || surface.Count < 2) throw new ArgumentException("Cần ít nhất hai điểm mặt dốc.");
            var stations = new List<Point2>();
            for (int i = 1; i < surface.Count; i++)
            {
                Point2 start = surface[i - 1], delta = surface[i] - start;
                double from = i == 1 ? RampParameters.BaseDiameter * .5 : 0;
                double to = delta.X - (i == surface.Count - 1 ? RampParameters.BaseDiameter * .5 : 0);
                if (to - from <= 0) continue;
                int divisions = Math.Max(1, (int)Math.Ceiling((to - from) / RampParameters.MaximumPostSpacing));
                if (stations.Count == 0) stations.Add(start + delta * (from / delta.X));
                for (int j = 1; j <= divisions; j++)
                    stations.Add(start + delta * ((from + (to - from) * j / divisions) / delta.X));
            }
            // A short change of slope must not create overlapping posts. Retain plan corners when possible.
            for (int i = 1; i < stations.Count; i++)
            {
                if (stations[i].X - stations[i - 1].X > RampParameters.PostWidth + .001) continue;
                bool preserve = corners != null && corners.Any(x => Math.Abs(x - stations[i].X) < .001);
                if (i > 1 && (preserve || i == stations.Count - 1)) stations.RemoveAt(i - 1);
                else stations.RemoveAt(i);
                i = Math.Max(0, i - 2);
            }
            for (int i = stations.Count - 1; i > 0; i--)
            {
                double span = stations[i].X - stations[i - 1].X;
                int count = (int)Math.Ceiling(span / RampParameters.MaximumPostSpacing);
                for (int j = count - 1; j > 0; j--)
                {
                    double x = stations[i - 1].X + span * j / count;
                    stations.Insert(i, new Point2(x, SurfaceAt(surface, x)));
                }
            }
            var bays = new List<RampRailingBay>();
            for (int i = 1; i < stations.Count; i++) bays.Add(new RampRailingBay(stations[i - 1], stations[i], surface, hasKerb));
            return bays.AsReadOnly();
        }

        private static double SurfaceAt(IReadOnlyList<Point2> surface, double x)
        {
            for (int i = 1; i < surface.Count; i++)
                if (x <= surface[i].X || i == surface.Count - 1)
                {
                    Point2 a = surface[i - 1], b = surface[i];
                    return a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
                }
            throw new ArgumentException("Không xác định được mặt dốc.");
        }

        private static double LowerEnvelope(PolylinePrimitive poly, double x)
        {
            double lowest = double.PositiveInfinity;
            for (int i = 0; i < poly.Vertices.Count; i++)
            {
                Point2 a = poly.Vertices[i], b = poly.Vertices[(i + 1) % poly.Vertices.Count];
                if (Math.Abs(b.X - a.X) < 1e-9 || x < Math.Min(a.X, b.X) - 1e-9 || x > Math.Max(a.X, b.X) + 1e-9) continue;
                lowest = Math.Min(lowest, a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X));
            }
            if (!NumericValidation.IsFinite(lowest)) throw new ArgumentException("Không xác định được mép dưới tay vịn.");
            return lowest;
        }

        internal static PolylinePrimitive TubeOutline(IReadOnlyList<Point2> path, double width,
            RailingMemberType memberType = RailingMemberType.HorizontalRail)
        {
            var points = new List<Point2>();
            foreach (Point2 point in Offset(path, width * .5).Concat(Offset(path, -width * .5).Reverse()))
                if (points.Count == 0 || (points.Last() - point).Length > 1e-7) points.Add(point);
            if ((points[0] - points.Last()).Length < 1e-7) points.RemoveAt(points.Count - 1);
            return new PolylinePrimitive(points,
                true, StairLayers.Railing, drawOnTop: true, railingMember: memberType);
        }

        // A widened landing can have a very short inset alongside a tiny flight. Offset curves
        // then form a loop; bridge that pocket at the intersection rather than folding the frame back.
        internal static IReadOnlyList<Point2> RemoveLoops(IReadOnlyList<Point2> path)
        {
            var result = new List<Point2>();
            foreach (Point2 point in path)
            {
                if (result.Count > 0 && (point - result.Last()).Length < 1e-7) continue;
                result.Add(point);
                bool clipped;
                do
                {
                    clipped = false;
                    for (int i = 0; i < result.Count - 3; i++)
                    {
                        if (!Intersection(result[i], result[i + 1], result[result.Count - 2], result.Last(), out Point2 hit)) continue;
                        Point2 last = result.Last();
                        result.RemoveRange(i + 1, result.Count - i - 1);
                        if ((hit - result.Last()).Length > 1e-7) result.Add(hit);
                        if ((last - result.Last()).Length > 1e-7) result.Add(last);
                        clipped = true; break;
                    }
                } while (clipped);
            }
            return result.AsReadOnly();
        }

        private static bool Intersection(Point2 a, Point2 b, Point2 c, Point2 d, out Point2 hit)
        {
            hit = default(Point2);
            Point2 v = b - a, w = d - c;
            double cross = v.X * w.Y - v.Y * w.X;
            if (Math.Abs(cross) > 1e-9)
            {
                Point2 delta = c - a;
                double t = (delta.X * w.Y - delta.Y * w.X) / cross;
                double u = (delta.X * v.Y - delta.Y * v.X) / cross;
                if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) return false;
                hit = a + v * t; return true;
            }
            double square = v.X * v.X + v.Y * v.Y;
            if (square < 1e-12 || Math.Abs((c.X - a.X) * v.Y - (c.Y - a.Y) * v.X) > 1e-7 * v.Length) return false;
            foreach (Point2 candidate in new[] { c, d, b, a })
            {
                double t = ((candidate.X - a.X) * v.X + (candidate.Y - a.Y) * v.Y) / square;
                double q = w.X * w.X + w.Y * w.Y;
                double u = ((candidate.X - c.X) * w.X + (candidate.Y - c.Y) * w.Y) / q;
                if (t >= -1e-9 && t <= 1 + 1e-9 && u >= -1e-9 && u <= 1 + 1e-9) { hit = candidate; return true; }
            }
            return false;
        }

        internal static PolylinePrimitive RoundOutline(Point2 center, double diameter, RailingMemberType type)
        {
            return new PolylinePrimitive(Enumerable.Range(0, 4).Select(i => center
                + new Point2(Math.Cos(i * Math.PI / 2), Math.Sin(i * Math.PI / 2)) * (diameter * .5)),
                true, StairLayers.Railing, drawOnTop: true, railingMember: type,
                bulges: Enumerable.Repeat(Math.Tan(Math.PI / 8), 4));
        }

        // Exact intersection of parallel offsets, used for mitred tube centerlines and kerbs.
        internal static IReadOnlyList<Point2> Offset(IReadOnlyList<Point2> path, double distance)
        {
            var result = new List<Point2>();
            for (int i = 0; i < path.Count; i++)
            {
                Point2 before = i == 0 ? (path[1] - path[0]).Normalize() : (path[i] - path[i - 1]).Normalize();
                Point2 after = i == path.Count - 1 ? before : (path[i + 1] - path[i]).Normalize();
                double dot = before.X * after.X + before.Y * after.Y;
                if (dot < -.999999) throw new ArgumentException("Mép lan can gập ngược; điều chỉnh tuyến hoặc chiếu nghỉ.");
                Point2 shift = new Point2(-before.Y - after.Y, before.X + after.X) * (distance / (1 + dot));
                result.Add(path[i] + shift);
            }
            return result;
        }

        private static void AddRail(DrawingModel drawing, IEnumerable<Point2> points)
        { drawing.Polylines.Add(TubeOutline(points.ToArray(), RampParameters.HandrailDiameter, RailingMemberType.Handrail)); }
    }
}
