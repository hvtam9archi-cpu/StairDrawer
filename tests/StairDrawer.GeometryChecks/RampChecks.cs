using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RampChecks
{
    public static void Run()
    {
        int cases = 0;
        foreach (RampLayoutType shape in new[] { RampLayoutType.Straight, RampLayoutType.LShape, RampLayoutType.UShape })
        foreach (double rise in new[] { 10.0, 600, 1500, 3600 })
        foreach (double slope in new[] { 12.0, 20 })
        foreach (bool rails in new[] { false, true })
        {
            var p = new RampParameters(shape, rise, slope, drawHandrails: rails);
            CheckLayout(RampGeometry.CreateLayout(p)); cases++;
        }
        foreach (double run in new[] { 9000.0, 9001.0 })
        {
            var p = new RampParameters(RampLayoutType.Straight, run / 12);
            RampLayout layout = RampGeometry.CreateLayout(p);
            CheckLayout(layout);
            int flights = (int)Math.Ceiling(run / RampParameters.MaximumFlightRun);
            Need(layout.Parts.Count(part => part.Sloping) == flights, "Straight ramp split incorrectly at 9m");
            Need(layout.Parts.SelectMany(part => part.Path).All(pt => Math.Abs(pt.Y) < .001), "Straight ramp turns away from its axis");
            Need(Math.Abs(layout.Parts.Last().Path.Last().X - run - (flights + 1) * p.LandingLength) < .001,
                "Straight ramp lost run length or a landing");
            cases++;
        }
        var custom = new RampParameters(RampLayoutType.UserPath, 600);
        foreach (Point2[] path in new[]
        {
            new[] { new Point2(0, 0), new Point2(11000, 0) },
            new[] { new Point2(0, 0), new Point2(20000, 0) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, 9000) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, -9000) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(18000, 0) },
            new[] { new Point2(0, 0), new Point2(10000, 0), new Point2(16000, 6000) },
            new[] { new Point2(0, 0), new Point2(10000, 0), new Point2(10000, 9000), new Point2(0, 9000) }
        })
        {
            RampLayout layout;
            try { layout = RampGeometry.CreateLayout(custom, path); }
            catch (Exception error) { throw new InvalidOperationException("Custom path " + string.Join("; ", path.Select(pt => pt.X + "," + pt.Y)), error); }
            CheckLayout(layout);
            Need((layout.Parts[0].Path[0] - path[0]).Length < .001, "Custom path moved its origin");
            Need((layout.Parts.Last().Path.Last() - path.Last()).Length < .001, "Custom path changed its endpoint");
            Point2 offset = new Point2(1200000, -3400000);
            RampLayout translated = RampGeometry.CreateLayout(custom, path.Select(pt => pt + offset).ToArray());
            Need(Math.Abs(layout.SlopingLength - translated.SlopingLength) < .001, "WCS translation changed the slope");
            cases++;
        }
        Reject(() => new RampParameters(RampLayoutType.LShape, double.NaN));
        Reject(() => new RampParameters(RampLayoutType.LShape, slopeDenominator: 10));
        Reject(() => new RampParameters(RampLayoutType.LShape, clearWidth: 1000));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(5000, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(0, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(0, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(1000000, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(12000, 0),
            new Point2(12000, 12000), new Point2(6000, 12000), new Point2(6000, -6000) }));
        Console.WriteLine("PASS: " + cases + " ramp layouts, slope/rise conservation, flat landings, flight limits, WCS translation and invalid paths.");
    }
    private static void CheckLayout(RampLayout layout)
    {
        Need(layout.Parts.Count >= 3 && !layout.Parts.First().Sloping && !layout.Parts.Last().Sloping, "Missing end landings");
        Need(layout.Parts.Where(p => p.Sloping).All(p => p.Length <= 9000.001 && p.Length > 0), "Flight exceeds 9m");
        Need(layout.ActualSlopeDenominator >= layout.Parameters.SlopeDenominator - .001, "Ramp is too steep");
        for (int i = 1; i < layout.Parts.Count; i++)
            Need((layout.Parts[i - 1].Path.Last() - layout.Parts[i].Path.First()).Length < .001, "Route is disconnected");
        DrawingModel plan = RampGeometry.CreatePlan(layout), section = RampGeometry.CreateSection(layout);
        Need(plan.Dimensions.Any(d => Math.Abs(d.Measurement - layout.Parameters.ClearWidth) < .001), "Missing clear width dimension");
        Need(section.Dimensions.Any(d => Math.Abs(d.Rotation - Math.PI * .5) < 1e-6
            && Math.Abs(d.Measurement - layout.Parameters.Rise) < .001), "Incorrect total rise dimension");
        PolylinePrimitive finish = section.Polylines.Single(p => p.LayerName == StairLayers.Finish);
        Need(Math.Abs(finish.Vertices.Last().Y - layout.Parameters.Rise) < .001, "Section ends at wrong elevation");
        for (int i = 0; i < layout.Parts.Count; i++)
            Need(Math.Abs(finish.Vertices[i + 1].Y - finish.Vertices[i].Y) < .001 == !layout.Parts[i].Sloping, "Landing is sloping");
        foreach (DrawingModel drawing in new[] { plan, section })
        {
            Need(drawing.Polylines.SelectMany(p => p.Vertices).All(pt => NumericValidation.IsFinite(pt.X) && NumericValidation.IsFinite(pt.Y)), "Non-finite ramp geometry");
            Need(drawing.Polylines.Any(p => p.LayerName == StairLayers.Railing) == layout.Parameters.DrawHandrails, "Handrail toggle failed");
            foreach (PolylinePrimitive poly in drawing.Polylines.Where(p => p.Closed))
            {
                double area = Enumerable.Range(0, poly.Vertices.Count).Sum(i => poly.Vertices[i].X * poly.Vertices[(i + 1) % poly.Vertices.Count].Y
                    - poly.Vertices[(i + 1) % poly.Vertices.Count].X * poly.Vertices[i].Y);
                Need(Math.Abs(area) > 1, "Degenerate ramp boundary");
            }
        }
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Invalid ramp accepted");
    }
    private static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
