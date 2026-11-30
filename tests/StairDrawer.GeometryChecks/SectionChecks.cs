using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class SectionChecks
{
    public static void Run()
    {
        int count = 0, channels = 0;
        foreach (StairPlanType shape in Enum.GetValues(typeof(StairPlanType)))
        foreach (bool landing in shape == StairPlanType.Straight ? new[] { false, true } : new[] { false })
        foreach (GlassMountType mount in Enum.GetValues(typeof(GlassMountType)))
        foreach (double finish in new[] { 5.0, 20, 100 })
        foreach (double cut in new[] { .12, .5, .84 })
        foreach (bool reverse in new[] { false, true })
        {
            var p = new StairSectionParameters(shape, 3600, 20, shape == StairPlanType.Straight && !landing ? 20 : 10,
                250, 1000, 120, finish, true, StairRailingType.Glass, 900, default, 1000, 1400, landing, 100,
                new StairCutSelection(cut, reverse)).WithGlassOptions(new GlassRailingOptions(GlassRailingType.Frameless, mount));
            DrawingModel model = StairSectionGeometry.Create(p);
            PolylinePrimitive[] glass = model.Polylines.Where(a => a.LayerName == StairLayers.RailingGlass && a.Closed).ToArray();
            Need(glass.Length > 0 && glass.SelectMany(a => a.Vertices).All(a => a.Y >= finish - 1e-6), "Glass extends below ±0.000");
            Need(model.Dimensions.Any(d => Math.Abs(d.Measurement - 3600) < 1e-6), "Missing floor-height dimension");
            Need(model.Dimensions.Count > 3 && model.Dimensions.All(d => d.Measurement > 0 && d.Scale % 5 == 0), "Invalid section dimensions");
            Need(model.Texts.Count(t => t.LayerName == StairLayers.SectionLevel) == 2
                && model.Texts.Any(t => t.Text == "±0.000") && model.Texts.Any(t => t.Text == "+3.600"), "Missing shared section levels");
            Need(model.Texts.Where(t => t.LayerName == StairLayers.SectionLevel).All(t => Math.Abs(t.Height - model.Dimensions[0].Scale * 2) < 1e-6),
                "Level text does not use the section annotation scale");
            if (mount == GlassMountType.RecessedChannel)
            {
                double depth = Math.Min(80, p.WaistSlabThickness * .55) + 8;
                foreach (WipeoutPrimitive profile in model.Wipeouts.Where(m => m.LayerName == StairLayers.Railing && m.Boundary.Count == 4))
                {
                    IReadOnlyList<Point2> points = profile.Boundary;
                    if (Math.Abs(points[0].X - points[3].X) > 1e-6 || Math.Abs(points[3].Y - points[0].Y - depth) > 1e-6
                        || Math.Abs(points[1].X - points[0].X) < 100) continue;
                    double top = (points[2].Y + points[3].Y) * .5;
                    PolylinePrimitive pane = glass.FirstOrDefault(g => g.Vertices.Count == 4
                        && Math.Abs(g.Vertices[0].X - points[0].X) < 1e-6 && Math.Abs(g.Vertices[1].X - points[1].X) < 1e-6
                        && Math.Abs((g.Vertices[2].Y + g.Vertices[3].Y) * .5 - top - (p.RailingHeight - 50 - 8)) < 1e-6);
                    Need(pane != null, "Recessed channel has no matching exposed pane");
                    double bottom = (pane.Vertices[0].Y + pane.Vertices[1].Y) * .5;
                    Need(bottom >= top + 2 - 1e-6, "Glass overlaps the recessed channel");
                    channels++;
                }
            }
            count++;
        }
        Need(channels > 0, "No visible recessed channels were checked");
        foreach (bool reverse in new[] { false, true })
        {
            var p = new StairSectionParameters(StairPlanType.Straight, 3600, 20, 20, 250, 1000, 120, 20,
                false, StairRailingType.Iron, 900, sectionCut: new StairCutSelection(.5, reverse));
            DrawingModel model = StairSectionGeometry.Create(p);
            foreach (double expected in new[] { 250.0, 180, 1000, 4750, 5750, 3600 })
                Need(model.Dimensions.Any(d => Math.Abs(d.Measurement - expected) < 1e-6), "Missing actual section dimension: " + expected
                    + "; reverse=" + reverse + "; actual=" + string.Join(",", model.Dimensions.Select(d => d.Measurement.ToString("0.###"))));
            Need(model.Dimensions.All(d => Math.Abs(d.Measurement - 900) > 1e-6), "Railing dimension exists with railing disabled");
        }
        Console.WriteLine("PASS: " + count + " section cases; glass above finished floor, " + channels
            + " separate recessed channels, shared floor levels and actual section dimensions.");
    }

    private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
