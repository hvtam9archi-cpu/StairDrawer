using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // A single supported railing route. Plan and developed elevation use exactly the same stations.
    internal sealed class RampRailingSide
    {
        private RampRailingSide(bool left, IReadOnlyList<Point2> path, IReadOnlyList<Point2> surface, RampParameters parameters)
        { Left = left; Path = path; Surface = surface; Parameters = parameters; }
        public RampParameters Parameters { get; }
        public bool Left { get; }
        public IReadOnlyList<Point2> Path { get; }
        public IReadOnlyList<Point2> Surface { get; }
        public IReadOnlyList<double> Corners => Enumerable.Range(1, Path.Count - 2).Where(i =>
            Math.Abs(Cross(Path[i] - Path[i - 1], Path[i + 1] - Path[i])) > 1e-6).Select(i => Surface[i].X).ToArray();
        public IReadOnlyList<RampRailingBay> Bays => RampRailingGeometry.CreateBays(Surface, Corners, Parameters.HasKerb);
        public Point2 At(double station)
        { return AtOnPath(Path, station); }
        public Point2 GripAt(double station)
        { return AtOnPath(GripPath, station); }
        private Point2 AtOnPath(IReadOnlyList<Point2> path, double station)
        {
            for (int i = 1; i < Surface.Count; i++)
                if (station <= Surface[i].X + 1e-7 || i == Surface.Count - 1)
                    return path[i - 1] + (path[i] - path[i - 1])
                        * ((station - Surface[i - 1].X) / (Surface[i].X - Surface[i - 1].X));
            throw new InvalidOperationException("Missing railing route.");
        }
        public IReadOnlyList<Point2> GripPath => RampRailingGeometry.Offset(Path,
            (Left ? -1 : 1) * (Parameters.PostPlaneOffset - RampParameters.HandrailDiameter * .5));

        public static RampRailingSide Create(RampLayout layout, bool left)
        {
            var edge = new List<Point2>();
            foreach (RampPart part in layout.Parts)
            foreach (Point2 point in left ? part.LeftEdge : part.RightEdge)
                if (edge.Count == 0 || (point - edge.Last()).Length > 1e-6) edge.Add(point);
            double inset = (left ? -1 : 1) * (layout.Parameters.SideMargin - layout.Parameters.PostPlaneOffset);
            var insetPath = new List<Point2>();
            for (int i = 0; i < edge.Count; i++)
            {
                Point2 before = (edge[i == 0 ? 1 : i] - edge[i == 0 ? 0 : i - 1]).Normalize();
                Point2 after = i == edge.Count - 1 ? before : (edge[i + 1] - edge[i]).Normalize();
                double dot = before.X * after.X + before.Y * after.Y;
                if (dot < -.999999)
                {
                    // The two inside slab edges touch in a minimum-gap U. Return around the end on the landing.
                    insetPath.Add(edge[i] + before * Math.Abs(inset) + new Point2(-before.Y, before.X) * inset);
                    insetPath.Add(edge[i] + before * Math.Abs(inset) + new Point2(-after.Y, after.X) * inset);
                }
                else insetPath.Add(edge[i] + new Point2(-before.Y - after.Y, before.X + after.X) * (inset / (1 + dot)));
            }
            IReadOnlyList<Point2> guard = RampRailingGeometry.RemoveLoops(insetPath);
            var path = new List<Point2>();
            var surface = new List<Point2>();
            double station = 0;
            for (int i = 1; i < guard.Count; i++)
            {
                Point2 a = guard[i - 1], delta = guard[i] - a;
                var fractions = new List<double> { 0, 1 };
                foreach (RampPart part in layout.Parts)
                for (int j = 0; j < part.Boundary.Count; j++)
                {
                    Point2 b = part.Boundary[j], line = part.Boundary[(j + 1) % part.Boundary.Count] - b;
                    double cross = Cross(delta, line);
                    if (Math.Abs(cross) < 1e-9) continue;
                    double t = Cross(b - a, line) / cross, u = Cross(b - a, delta) / cross;
                    if (t > 1e-8 && t < 1 - 1e-8 && u >= -1e-8 && u <= 1 + 1e-8) fractions.Add(t);
                }
                foreach (double t in fractions.OrderBy(value => value))
                {
                    Point2 point = a + delta * t;
                    if (path.Count > 0 && (point - path.Last()).Length < 1e-5) continue;
                    if (path.Count > 0) station += (point - path.Last()).Length;
                    path.Add(point); surface.Add(new Point2(station, FloorAt(layout, point)));
                }
            }
            // Remove redundant boundary intersections, retaining every actual plan corner and change in slope.
            for (int i = path.Count - 2; i > 0; i--)
            {
                Point2 a = path[i] - path[i - 1], b = path[i + 1] - path[i];
                Point2 c = surface[i] - surface[i - 1], d = surface[i + 1] - surface[i];
                if (Math.Abs(Cross(a.Normalize(), b.Normalize())) < 1e-8 && a.X * b.X + a.Y * b.Y > 0
                    && Math.Abs(Cross(c.Normalize(), d.Normalize())) < 1e-8)
                { path.RemoveAt(i); surface.RemoveAt(i); }
            }
            return new RampRailingSide(left, path.AsReadOnly(), surface.AsReadOnly(), layout.Parameters);
        }

        internal static double FloorAt(RampLayout layout, Point2 point)
        {
            double elevation = 0;
            foreach (RampPart part in layout.Parts)
            {
                if (Contains(part.Boundary, point))
                {
                    if (!part.Sloping) return elevation;
                    Point2 along = (part.Path.Last() - part.Path.First()).Normalize(), offset = point - part.Path.First();
                    return elevation + Math.Max(0, Math.Min(part.Length, offset.X * along.X + offset.Y * along.Y)) / 12;
                }
                if (part.Sloping) elevation += part.Length / 12;
            }
            throw new ArgumentException("Tim lan can nằm ngoài mặt bản dốc / chiếu nghỉ.");
        }
        private static bool Contains(IReadOnlyList<Point2> polygon, Point2 point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Point2 a = polygon[j], b = polygon[i], edge = b - a, delta = point - a;
                double dot = delta.X * edge.X + delta.Y * edge.Y;
                if (edge.Length > 1e-9 && Math.Abs(Cross(edge, delta)) / edge.Length < 1e-4
                    && dot >= -1e-4 && dot <= edge.Length * edge.Length + 1e-4) return true;
                if ((a.Y > point.Y) != (b.Y > point.Y)
                    && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }
        private static double Cross(Point2 a, Point2 b) => a.X * b.Y - a.Y * b.X;
    }
}
