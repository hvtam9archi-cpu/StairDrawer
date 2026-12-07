using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampPlanMarkings
    {
        public static void AddGrooves(DrawingModel drawing, RampPart part, double? walkingWidth = null)
        {
            if (!part.Sloping) return;
            Point2 along = (part.Path.Last() - part.Path.First()).Normalize();
            Point2 across = new Point2(-along.Y, along.X);
            // Reach the actual two slab outlines, rather than stopping inside the clear passage.
            double half = part.Boundary.Max(point => Math.Abs((point.X - part.Path[0].X) * across.X
                + (point.Y - part.Path[0].Y) * across.Y));
            if (walkingWidth.HasValue) half = walkingWidth.Value * .5;
            int insideCount = Math.Max(1, (int)Math.Ceiling(part.Length / RampParameters.GrooveMarkPitch));
            double first = (part.Length - (insideCount - 1) * RampParameters.GrooveMarkPitch) * .5;
            Point2 World(Point2 local) => part.Path.First() + along * local.X + across * local.Y;
            // Continue the 45-degree pattern beyond the upper end, then trim each branch to the flight.
            // The short V's at the entry and clipped branches at the exit fill the formerly empty triangles.
            for (int i = 0; ; i++)
            {
                double tip = first + i * RampParameters.GrooveMarkPitch;
                if (tip >= part.Length + half - 1e-7) break;
                var chevron = new[] { new Point2(tip - half, -half), new Point2(tip, 0), new Point2(tip - half, half) };
                List<Point2> piece = null;
                void Emit()
                {
                    if (piece != null && piece.Count >= 2)
                        drawing.Polylines.Add(new PolylinePrimitive(piece.Select(World), false, StairLayers.RampGrooves));
                    piece = null;
                }
                for (int branch = 1; branch < chevron.Length; branch++)
                {
                    if (!ClipToFlight(chevron[branch - 1], chevron[branch], part.Length, out Point2 a, out Point2 b))
                    { Emit(); continue; }
                    if (piece == null || (piece.Last() - a).Length > 1e-7) { Emit(); piece = new List<Point2> { a }; }
                    piece.Add(b);
                }
                // Do not join disconnected branches by an invented line along the end of the ramp.
                Emit();
            }
        }

        private static bool ClipToFlight(Point2 a, Point2 b, double length, out Point2 first, out Point2 last)
        {
            Point2 delta = b - a;
            double atStart = -a.X / delta.X, atEnd = (length - a.X) / delta.X;
            double from = Math.Max(0, Math.Min(atStart, atEnd)), to = Math.Min(1, Math.Max(atStart, atEnd));
            first = last = default(Point2);
            if (to <= from + 1e-9) return false;
            Point2 c = a + delta * from, d = a + delta * to;
            first = new Point2(Math.Max(0, Math.Min(length, c.X)), c.Y);
            last = new Point2(Math.Max(0, Math.Min(length, d.X)), d.Y);
            return (last - first).Length > .001;
        }

        public static void MaskLabel(DrawingModel drawing, Point2 position, double height, double angle, int characters)
        {
            // Reserve space behind the caption without breaking a groove into unrelated fragments.
            Point2 along = new Point2(Math.Cos(angle), Math.Sin(angle)), across = new Point2(-along.Y, along.X);
            double halfWidth = height * (characters * .34 + .4), halfHeight = height * .75;
            drawing.Wipeouts.Add(new WipeoutPrimitive(new[] { position - along * halfWidth - across * halfHeight,
                position + along * halfWidth - across * halfHeight, position + along * halfWidth + across * halfHeight,
                position - along * halfWidth + across * halfHeight }, StairLayers.RampGrooves));
        }

        public static void AddDirection(DrawingModel drawing, RampLayout layout)
        {
            int first = Enumerable.Range(0, layout.Parts.Count).First(i => layout.Parts[i].Sloping);
            int last = Enumerable.Range(0, layout.Parts.Count).Last(i => layout.Parts[i].Sloping);
            var path = new List<Point2>();
            // Keep all turns and intermediate landings. Only the entry/exit landing is outside the arrow.
            for (int i = first; i <= last; i++)
            foreach (Point2 point in layout.Parts[i].Path)
            {
                if (path.Count > 0 && (point - path.Last()).Length < .001) continue;
                while (path.Count >= 2)
                {
                    Point2 a = (path.Last() - path[path.Count - 2]).Normalize(), b = (point - path.Last()).Normalize();
                    if (a.X * b.X + a.Y * b.Y < 1 - 1e-10) break;
                    path.RemoveAt(path.Count - 1);
                }
                path.Add(point);
            }
            // Use the same three components and stroke widths as the stair arrow on Codex/New.
            StairPlanGeometry.AddDirectionPath(drawing, path.ToArray(), layout.Parameters.ClearWidth);
        }
    }
}
