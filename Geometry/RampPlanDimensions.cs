using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampPlanDimensions
    {
        public static void Add(DrawingModel drawing, RampLayout layout, IReadOnlyList<Point2> footprint, int scale)
        {
            var parts = layout.Parts;
            RampParameters p = layout.Parameters;
            for (int i = 0; i < parts.Count;)
            {
                if (parts[i].Path.Count > 2) { i++; continue; }
                int first = i;
                Point2 axis = (parts[i].Path.Last() - parts[i].Path.First()).Normalize();
                while (++i < parts.Count && parts[i].Path.Count == 2
                    && Dot((parts[i].Path.Last() - parts[i].Path.First()).Normalize(), axis) > 1 - 1e-9) { }
                AddRun(drawing, parts, first, i, axis, footprint, p, scale);
            }

            bool hasReturn = parts.Any(part => part.Path.Count == 4);
            AddOpening(drawing, parts.First(), true, p, scale, includeDeck: !hasReturn);
            AddOpening(drawing, parts.Last(), false, p, scale, includeDeck: false);
            if (p.ClearWidth < p.LandingLength - .001)
            {
                RampPart flight = parts.First(part => part.Sloping);
                Point2 along = (flight.Path.Last() - flight.Path.First()).Normalize();
                Point2 normal = Normal(along);
                Point2 at = flight.Path.First() + along * Math.Min(flight.Length * .2, 8 * scale);
                AddDim(drawing, at - normal * (p.ClearWidth * .5), at + normal * (p.ClearWidth * .5), at, normal, scale);
            }
            for (int i = 1; i < parts.Count - 1; i++)
                if (parts[i].Path.Count == 4)
                    AddReturnWidth(drawing, parts[i], parts[i - 1], parts[i + 1], p, scale);
        }

        private static void AddRun(DrawingModel drawing, IReadOnlyList<RampPart> parts, int first, int end,
            Point2 axis, IReadOnlyList<Point2> footprint, RampParameters p, int scale)
        {
            Point2 start = parts[first].Path.First();
            Point2 side = Normal(axis);
            double left = footprint.Max(point => Dot(point - start, side));
            double right = -footprint.Min(point => Dot(point - start, side));
            if (right <= left) side *= -1;
            Point2 chainLine = start + side * (Math.Min(left, right) + 8 * scale);
            // Adjacent dimensions share the same edge witness and the same baseline.
            var witnesses = new List<Point2>();
            for (int i = first; i <= end; i++)
            {
                Point2 station = i == end ? parts[end - 1].Path.Last() : parts[i].Path.First();
                IEnumerable<Point2> edges = i > first ? parts[i - 1].Boundary : parts[first].Boundary;
                if (i > first && i < end) edges = edges.Concat(parts[i].Boundary);
                witnesses.Add(edges.Where(pt => Math.Abs(Dot(pt - station, axis)) < .001)
                    .OrderByDescending(pt => Dot(pt - station, side)).First());
            }
            // At an orthogonal bend the two projections each dimension up to the real outside corner.
            if (first > 0 && IsRightAngle(parts[first - 1]))
                witnesses.Insert(0, TurnEdge(parts[first - 1], axis * -1, side));
            if (end < parts.Count && IsRightAngle(parts[end]))
                witnesses.Add(TurnEdge(parts[end], axis, side));

            Point2 overallEnd = witnesses.Last();
            if (end < parts.Count && parts[end].Path.Count == 4)
            {
                overallEnd = TurnEdge(parts[end], axis, side);
                witnesses.Add(overallEnd - (axis + side) * p.SideMargin);
            }
            for (int i = 1; i < witnesses.Count; i++)
                AddDim(drawing, witnesses[i - 1], witnesses[i], chainLine, axis, scale);
            bool leavesReturn = first > 0 && parts[first - 1].Path.Count == 4;
            if (witnesses.Count > 2 && !leavesReturn)
                AddDim(drawing, witnesses[0], overallEnd, chainLine + side * (8 * scale), axis, scale);
        }

        private static bool IsRightAngle(RampPart part) => part.Path.Count == 3
            && Math.Abs(Dot((part.Path[1] - part.Path[0]).Normalize(), (part.Path[2] - part.Path[1]).Normalize())) < 1e-7;

        private static Point2 TurnEdge(RampPart turn, Point2 along, Point2 side)
        {
            Point2 origin = turn.Path[0];
            double extreme = turn.Boundary.Max(point => Dot(point - origin, along));
            return turn.Boundary.Where(point => Math.Abs(Dot(point - origin, along) - extreme) < .001)
                .OrderByDescending(point => Dot(point - origin, side)).First();
        }

        private static void AddOpening(DrawingModel drawing, RampPart landing, bool start, RampParameters p, int scale, bool includeDeck)
        {
            Point2 axis = (landing.Path.Last() - landing.Path.First()).Normalize(), across = Normal(axis);
            Point2 mouth = start ? landing.Path.First() : landing.Path.Last();
            Point2 outside = axis * (start ? -1 : 1);
            double clear = p.LandingLength * .5;
            double extension = RampParameters.HandrailExtension + RampParameters.HandrailBendRadius
                + RampParameters.HandrailDiameter * .5;
            Point2 line = mouth + outside * Math.Max(8 * scale, extension + 3 * scale);
            AddDim(drawing, mouth - across * clear, mouth + across * clear, line, across, scale);
            if (includeDeck)
            {
                double halfDeck = clear + p.SideMargin;
                AddDim(drawing, mouth - across * halfDeck, mouth + across * halfDeck, line + outside * (8 * scale), across, scale);
            }
        }

        private static void AddReturnWidth(DrawingModel drawing, RampPart turn, RampPart lowerFlight, RampPart upperFlight,
            RampParameters p, int scale)
        {
            Point2 lower = turn.Path.First(), upper = turn.Path.Last();
            Point2 along = (turn.Path[1] - lower).Normalize(), across = (upper - lower).Normalize();
            double halfDeck = p.ClearWidth * .5 + p.SideMargin;
            Point2 outer = TurnEdge(turn, along, across);
            double depth = Dot(outer - lower, along);
            Point2 farLower = lower + along * depth, farUpper = upper + along * depth;
            Point2 line = outer + along * (8 * scale);
            AddDim(drawing, farLower - along * p.SideMargin - across * (p.ClearWidth * .5),
                farUpper - along * p.SideMargin + across * (p.ClearWidth * .5), line, across, scale);
            AddDim(drawing, farLower - across * halfDeck, farUpper + across * halfDeck, line + along * (8 * scale), across, scale);
            // Measure the physical slot between slabs where both adjacent flights exist.
            double run = Math.Min(lowerFlight.Length, upperFlight.Length);
            Point2 shift = along * Math.Min(run * .5, Math.Max(12 * scale, run * .15));
            AddDim(drawing, lower + across * halfDeck - shift, upper - across * halfDeck - shift, lower - shift, across, scale);
        }

        private static void AddDim(DrawingModel drawing, Point2 a, Point2 b, Point2 line, Point2 axis, int scale)
        {
            if (Math.Abs(Dot(b - a, axis)) <= .001) return;
            if (axis.X < -1e-9 || Math.Abs(axis.X) <= 1e-9 && axis.Y < 0) axis *= -1;
            if (Dot(b - a, axis) < 0) { Point2 temp = a; a = b; b = temp; }
            drawing.Dimensions.Add(new DimensionPrimitive(a, b, line, Math.Atan2(axis.Y, axis.X), scale));
        }

        private static double Dot(Point2 a, Point2 b) => a.X * b.X + a.Y * b.Y;
        private static Point2 Normal(Point2 point) => new Point2(-point.Y, point.X);
    }
}
