using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // Finish layers follow the slope. The supporting slab is horizontal; a variable-depth fill bridges the two.
    internal static class RampFloorAssembly
    {
        internal static IReadOnlyList<Point2> AtDepth(IReadOnlyList<Point2> surface, double depth)
            => depth == 0 ? surface : RampRailingGeometry.Offset(surface, -depth);

        internal static double BaseTop(RampParameters p, IReadOnlyList<Point2> surface)
            => AtDepth(surface, p.FinishBuildUp).Min(point => point.Y);

        internal static void AddLongitudinal(DrawingModel drawing, RampParameters p, IReadOnlyList<Point2> surface, bool onWalkingStrip)
        {
            if (onWalkingStrip)
            {
                AddBand(drawing, surface, 0, p.FinishThickness, p.FloorFinish == RampFloorFinish.RoughStone ? StairLayers.RampStone : StairLayers.RampMortar);
                if (p.BeddingThickness > 0) AddBand(drawing, surface, p.FinishThickness, p.FinishBuildUp, StairLayers.RampMortar);
            }
            var top = AtDepth(surface, p.FinishBuildUp);
            double baseY = BaseTop(p, surface);
            Box(drawing, new Point2(Math.Min(surface.First().X, top.First().X), baseY - p.SlabThickness),
                new Point2(Math.Max(surface.Last().X, top.Last().X), baseY), StairLayers.Concrete);
            // Trim portions at zero depth so the fill boundary has no overlapping return edges or zero-area tails.
            int first = 0, last = top.Count - 1;
            while (first < last && top[first + 1].Y <= baseY + 1e-7) first++;
            while (last > first && top[last - 1].Y <= baseY + 1e-7) last--;
            if (top.Any(point => point.Y > baseY + 1e-7))
            {
                var fill = top.Skip(first).Take(last - first + 1).ToList();
                if (fill.Last().Y > baseY + 1e-7) fill.Add(new Point2(fill.Last().X, baseY));
                if (fill.First().Y > baseY + 1e-7) fill.Add(new Point2(fill.First().X, baseY));
                drawing.Polylines.Add(new PolylinePrimitive(fill, true, StairLayers.RampSlopeFill));
            }
            drawing.Lines.Add(new LinePrimitive(new Point2(surface.First().X - 150, baseY),
                new Point2(surface.Last().X + 150, baseY), StairLayers.SectionVisible));
            drawing.Polylines.Add(new PolylinePrimitive(surface, false, StairLayers.Finish));
        }

        private static void AddBand(DrawingModel d, IReadOnlyList<Point2> surface, double top, double bottom, string layer)
        {
            d.Polylines.Add(new PolylinePrimitive(AtDepth(surface, top).Concat(AtDepth(surface, bottom).Reverse()), true, layer));
        }

        internal static void AddTransverse(DrawingModel d, RampParameters p, Point2 origin,
            double left, double right, double finishLeft, double finishRight, double slope, double riseAboveBase = 0)
        {
            double factor = Math.Sqrt(1 + slope * slope);
            double baseY = -p.FinishBuildUp - riseAboveBase;
            double finishBottom = -p.FinishBuildUp * factor;
            if (baseY > finishBottom + 1e-7)
                throw new ArgumentException("Mặt cắt phải nằm trên sàn nền ngang.");
            Box(d, origin + new Point2(left, baseY - p.SlabThickness),
                origin + new Point2(right, baseY), StairLayers.Concrete);
            if (finishBottom > baseY + 1e-7)
                Box(d, origin + new Point2(left, baseY), origin + new Point2(right, finishBottom), StairLayers.RampSlopeFill);
            double finish = p.FinishThickness * factor;
            Box(d, origin + new Point2(finishLeft, -finish), origin + new Point2(finishRight, 0),
                p.FloorFinish == RampFloorFinish.RoughStone ? StairLayers.RampStone : StairLayers.RampMortar);
            if (p.BeddingThickness > 0)
                Box(d, origin + new Point2(finishLeft, -p.FinishBuildUp * factor), origin + new Point2(finishRight, -finish), StairLayers.RampMortar);
            d.Lines.Add(new LinePrimitive(origin + new Point2(finishLeft, 0), origin + new Point2(finishRight, 0), StairLayers.Finish));
        }

        internal static void AddKerbCross(DrawingModel d, RampParameters p, Point2 origin, double left, double right, double slope)
        {
            if (!p.HasKerb) return;
            Box(d, origin + new Point2(left, -p.FinishBuildUp * Math.Sqrt(1 + slope * slope)),
                origin + new Point2(right, RampParameters.KerbHeight), StairLayers.RampKerbCut);
        }

        internal static void Box(DrawingModel d, Point2 a, Point2 b, string layer)
        {
            d.Polylines.Add(new PolylinePrimitive(new[] { a, new Point2(b.X, a.Y), b, new Point2(a.X, b.Y) }, true, layer));
        }
    }
}
