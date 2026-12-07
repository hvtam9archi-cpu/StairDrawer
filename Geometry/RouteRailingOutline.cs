using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;
using static StairDrawer.Models.RailingRouteSegment;

namespace StairDrawer.Geometry
{
    internal static class RouteRailingOutline
    {
        private const double Tolerance = 1e-6;

        public static IEnumerable<PolylinePrimitive> Tube(IReadOnlyList<RailingRouteSegment> route,
            double width, RailingMemberType type, bool closed = false, bool roundCaps = false)
        {
            var left = Offset(route, width * .5, closed);
            var right = Offset(route, -width * .5, closed);
            if (closed)
            {
                // A ring has an inner and outer boundary without artificial radial joints.
                yield return Polyline(left, type);
                yield return Polyline(right, type);
                yield break;
            }
            Point2 a = left.Last().End, b = right.Last().End;
            Point2 c = right[0].Start, d = left[0].Start;
            left.Add(roundCaps ? FromBulge(a, b, -1) : Line(a, b));
            left.AddRange(right.AsEnumerable().Reverse().Select(curve => curve.Reverse()));
            left.Add(roundCaps ? FromBulge(c, d, -1) : Line(c, d));
            yield return Polyline(left, type);
        }

        private static PolylinePrimitive Polyline(IReadOnlyList<RailingRouteSegment> curves, RailingMemberType type)
        {
            // Split long sweeps into quadrants while preserving the exact centre, radius and bulge.
            var pieces = new List<RailingRouteSegment>();
            foreach (var curve in curves)
            {
                int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(curve.Sweep) / (Math.PI * .5) - 1e-9));
                for (int i = 0; i < count; i++) pieces.Add(curve.Subcurve((double)i / count, (double)(i + 1) / count));
            }
            return new PolylinePrimitive(pieces.Select(piece => piece.Start), true, StairLayers.Railing,
                drawOnTop: true, railingMember: type, bulges: pieces.Select(piece => piece.Bulge));
        }

        private static List<RailingRouteSegment> Offset(IReadOnlyList<RailingRouteSegment> route, double width, bool closed)
        {
            var offset = route.Select(segment => segment.Offset(width)).ToArray();
            for (int i = 0; i < (closed ? offset.Length : offset.Length - 1); i++)
            {
                int next = (i + 1) % offset.Length;
                RailingRouteSegment a = offset[i], b = offset[next];
                if ((a.End - b.Start).Length <= Tolerance) continue;
                Point2 corner = route[i].End;
                double miterLimit = 4 * Math.Abs(width);
                foreach (Point2 point in Intersections(a, b).OrderBy(pt => (pt - corner).Length))
                {
                    if ((point - corner).Length > miterLimit) break;
                    var end = a.WithEnd(point);
                    var start = b.WithStart(point);
                    if (!SameDirection(a, end) || !SameDirection(b, start)) continue;
                    offset[i] = end; offset[next] = start;
                    break;
                }
            }

            var result = new List<RailingRouteSegment>();
            for (int i = 0; i < offset.Length; i++)
            {
                result.Add(offset[i]);
                if (!closed && i == offset.Length - 1) break;
                Point2 end = offset[i].End, start = offset[(i + 1) % offset.Length].Start;
                // Use a bevel when the exact trim would reverse or extend a short curve too far.
                if ((end - start).Length > Tolerance) result.Add(Line(end, start));
            }
            return result;
        }

        private static bool SameDirection(RailingRouteSegment source, RailingRouteSegment trimmed)
        {
            if ((trimmed.End - trimmed.Start).Length <= Tolerance) return false;
            return source.IsArc
                ? source.Sweep * trimmed.Sweep > 0 && Math.Abs(trimmed.Sweep) < Math.PI * 2 - 1e-9
                : Dot(source.End - source.Start, trimmed.End - trimmed.Start) > 0;
        }

        private static IEnumerable<Point2> Intersections(RailingRouteSegment a, RailingRouteSegment b)
        {
            if (a.IsArc && b.IsArc) return CircleIntersections(a, b);
            if (a.IsArc) return LineCircleIntersections(b, a);
            if (b.IsArc) return LineCircleIntersections(a, b);
            Point2 u = (a.End - a.Start).Normalize(), v = (b.End - b.Start).Normalize();
            double cross = Cross(u, v);
            if (Math.Abs(cross) < 1e-9) return Array.Empty<Point2>();
            return new[] { a.Start + u * (Cross(b.Start - a.Start, v) / cross) };
        }

        private static IEnumerable<Point2> LineCircleIntersections(RailingRouteSegment line, RailingRouteSegment circle)
        {
            Point2 axis = (line.End - line.Start).Normalize();
            Point2 middle = line.Start + axis * Dot(circle.Center - line.Start, axis);
            double d = (middle - circle.Center).Length;
            if (d > circle.Radius) return Array.Empty<Point2>();
            double half = Math.Sqrt((circle.Radius + d) * (circle.Radius - d));
            return new[] { middle + axis * half, middle - axis * half };
        }

        private static IEnumerable<Point2> CircleIntersections(RailingRouteSegment a, RailingRouteSegment b)
        {
            Point2 delta = b.Center - a.Center;
            double distance = delta.Length, r = a.Radius, s = b.Radius;
            if (distance < Tolerance || distance > r + s || distance < Math.Abs(r - s)) return Array.Empty<Point2>();
            Point2 axis = delta / distance;
            double along = ((r - s) * (r + s) + distance * distance) / (2 * distance);
            Point2 middle = a.Center + axis * along;
            double half = Math.Sqrt(Math.Max(0, (r + along) * (r - along)));
            return new[] { middle + Left(axis) * half, middle - Left(axis) * half };
        }
    }
}
