using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static partial class StairSectionGeometry
    {
        private static void AddSectionDimensions(DrawingModel drawing, StairSectionParameters parameters)
        {
            Point2[] material = drawing.Polylines.Where(p => p.LayerName == StairLayers.Concrete
                || p.LayerName == StairLayers.Brick || p.LayerName == StairLayers.Finish).SelectMany(p => p.Vertices).ToArray();
            if (material.Length == 0) return;
            double left = material.Min(p => p.X), right = material.Max(p => p.X);
            double bottom = material.Min(p => p.Y);
            double lowerLevel = parameters.FinishThickness, upperLevel = lowerLevel + parameters.FloorHeight;
            Point2[] geometry = drawing.Polylines.SelectMany(p => p.Vertices)
                .Concat(drawing.Lines.SelectMany(l => new[] { l.Start, l.End })).ToArray();
            double width = Math.Max(right, geometry.Max(p => p.X)) - Math.Min(left, geometry.Min(p => p.X));
            double height = Math.Max(upperLevel, geometry.Max(p => p.Y)) - Math.Min(bottom, lowerLevel);
            int scale = StairSheetLayout.MinimumScale(width, height);
            while (scale <= StairSheetLayout.MaximumScale
                && !StairSheetLayout.Fits(width + 40 * scale, height + 32 * scale, scale))
                scale += StairSheetLayout.ScaleStep;
            if (scale > StairSheetLayout.MaximumScale)
                throw new ArgumentException("Mặt cắt và dim vượt phạm vi khung A3 ngang 1:1000.");

            List<double> stations = SectionDimensionStations(parameters);
            // Keep nominal structural stations when the stone nosing projects beyond them.
            double first = stations.First(), last = stations.Last();
            double finishProjection = NosingProjection + parameters.FinishThickness + .001;
            if (Math.Abs(left - first) <= finishProjection) left = first;
            if (Math.Abs(right - last) <= finishProjection) right = last;
            stations = stations.Where(x => x > left + .001 && x < right - .001).ToList();
            stations.Insert(0, left); stations.Add(right);
            for (int i = 1; i < stations.Count; i++)
                AddSectionDimension(drawing, new Point2(stations[i - 1], lowerLevel), new Point2(stations[i], lowerLevel),
                    new Point2(left, bottom - 8 * scale), 0, scale);
            if (stations.Count > 2)
                AddSectionDimension(drawing, new Point2(left, lowerLevel), new Point2(right, lowerLevel),
                    new Point2(left, bottom - 16 * scale), 0, scale);

            AddSectionDimension(drawing, new Point2(right, lowerLevel), new Point2(right, upperLevel),
                new Point2(right + 18 * scale, lowerLevel), Math.PI * .5, scale);
            var levels = new List<double> { lowerLevel };
            if (parameters.PlanType != StairPlanType.Straight || parameters.HasStraightLanding)
            {
                levels.Add(lowerLevel + parameters.FirstFlightRisers * parameters.RiserHeight);
                if (parameters.TurnSteps.TotalRisers > 0)
                    levels.Add(lowerLevel + (parameters.FirstFlightRisers + parameters.TurnSteps.TotalRisers) * parameters.RiserHeight);
            }
            levels.Add(upperLevel);
            if (levels.Count > 2)
                for (int i = 1; i < levels.Count; i++)
                    AddSectionDimension(drawing, new Point2(right, levels[i - 1]), new Point2(right, levels[i]),
                        new Point2(right + 10 * scale, lowerLevel), Math.PI * .5, scale);

            AddSectionLevel(drawing, left, right, lowerLevel, "±0.000", scale);
            AddSectionLevel(drawing, left, right, upperLevel,
                "+" + (parameters.FloorHeight / 1000).ToString("0.000", CultureInfo.InvariantCulture), scale);
            AddSectionStepDimensions(drawing, parameters, left, scale);
        }

        private static List<double> SectionDimensionStations(StairSectionParameters parameters)
        {
            double run = (parameters.FirstFlightRisers - 1) * parameters.TreadDepth;
            var stations = new List<double> { 0, run };
            if (parameters.PlanType == StairPlanType.Straight && parameters.HasStraightLanding)
            {
                double upperStart = run + parameters.PlanLandingDepth;
                stations.Add(upperStart);
                stations.Add(upperStart + (parameters.SecondFlightRisers - 1) * parameters.TreadDepth);
                stations.Add(stations.Last() + parameters.LandingLength);
            }
            else
            {
                stations.Add(run + (parameters.PlanType == StairPlanType.Straight
                    ? parameters.LandingLength : parameters.PlanLandingDepth));
                if (parameters.PlanType == StairPlanType.UShape)
                    stations.Add(run - (parameters.SecondFlightRisers - 1) * parameters.TreadDepth);
            }
            var ordered = new List<double>();
            foreach (double station in stations.Select(x => parameters.SectionCut.ReverseView ? -x : x).OrderBy(x => x))
                if (ordered.Count == 0 || Math.Abs(station - ordered[ordered.Count - 1]) > .001) ordered.Add(station);
            return ordered;
        }

        private static void AddSectionStepDimensions(DrawingModel drawing, StairSectionParameters parameters, double left, int scale)
        {
            var bricks = drawing.Polylines.Where(p => p.LayerName == StairLayers.Brick && p.Closed)
                .Select(p => p.Vertices).ToArray();
            var treads = new List<StairDetailTread>();
            foreach (PolylinePrimitive finish in drawing.Polylines.Where(p => p.LayerName == StairLayers.Finish && p.Closed))
                if (StairDetailTread.TryCreate(finish.Vertices, out StairDetailTread tread)
                    && StairAutomaticDetailGeometry.HasCutMaterial(tread, bricks)) treads.Add(tread);
            foreach (StairDetailTread a in treads.OrderBy(t => Math.Abs(t.Nosing.Y - parameters.FloorHeight * .5)))
            {
                StairDetailTread b = treads.FirstOrDefault(t =>
                    Math.Abs((t.Nosing - a.Nosing).X - a.Along.X * parameters.TreadDepth) < .001
                    && Math.Abs((t.Nosing - a.Nosing).Y - parameters.RiserHeight) < .001);
                if (b == null) continue;
                AddSectionDimension(drawing, a.Nosing, b.Nosing,
                    new Point2(a.Nosing.X, b.Nosing.Y + 4 * scale), 0, scale);
                AddSectionDimension(drawing, a.Nosing, b.Nosing,
                    new Point2(Math.Max(a.Nosing.X, b.Nosing.X) + 4 * scale, a.Nosing.Y), Math.PI * .5, scale);
                break;
            }
            if (parameters.DrawRailing && treads.Count > 0)
            {
                Point2 start = treads.OrderBy(t => t.Nosing.Y).First().Nosing;
                AddSectionDimension(drawing, start, start + new Point2(0, parameters.RailingHeight),
                    new Point2(left - 6 * scale, start.Y), Math.PI * .5, scale);
            }
        }

        private static void AddSectionDimension(DrawingModel drawing, Point2 first, Point2 second, Point2 linePoint, double angle, int scale)
        {
            if ((second - first).Length > .001)
                drawing.Dimensions.Add(new DimensionPrimitive(first, second, linePoint, angle, scale));
        }

        private static void AddSectionLevel(DrawingModel drawing, double left, double right, double elevation, string label, int scale)
        {
            double x = left - 14 * scale;
            drawing.Lines.Add(new LinePrimitive(new Point2(x, elevation), new Point2(right + 7 * scale, elevation),
                StairLayers.SectionLevel, scale * .5));
            drawing.Polylines.Add(new PolylinePrimitive(new[] { new Point2(x + scale, elevation + scale),
                new Point2(x + 2 * scale, elevation), new Point2(x + 3 * scale, elevation + scale) }, false, StairLayers.SectionLevel));
            drawing.Texts.Add(new TextPrimitive(new Point2(x + 7 * scale, elevation + 2 * scale), label,
                2 * scale, 0, StairLayers.SectionLevel, TextAnchor.MiddleCenter));
        }
    }
}
