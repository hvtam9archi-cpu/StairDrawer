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
        foreach (double width in new[] { 1200.0, 1500 })
        {
            var p = new RampParameters(shape, rise, clearWidth: width, flightGap: 1500 - width + 200);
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
        var custom = new RampParameters(RampLayoutType.UserPath, 600, hasKerb: false);
        foreach (Point2[] path in new[]
        {
            new[] { new Point2(0, 0), new Point2(11000, 0) },
            new[] { new Point2(0, 0), new Point2(20000, 0) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, 9000) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, -9000) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(18000, 0) },
            new[] { new Point2(0, 0), new Point2(10000, 0), new Point2(16000, 6000) },
            new[] { new Point2(0, 0), new Point2(10000, 0), new Point2(10000, 9000), new Point2(0, 9000) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, 1700), new Point2(0, 1700) },
            new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(9000, -1700), new Point2(0, -1700) }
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
        Reject(() => new RampParameters(RampLayoutType.LShape, slopeDenominator: 20));
        Reject(() => new RampParameters(RampLayoutType.LShape, drawHandrails: false));
        Reject(() => new RampParameters(RampLayoutType.LShape, clearWidth: 1000));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(3100, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(9000, 0), new Point2(0, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(0, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(1000000, 0) }));
        Reject(() => RampGeometry.CreateLayout(custom, new[] { new Point2(0, 0), new Point2(12000, 0),
            new Point2(12000, 12000), new Point2(6000, 12000), new Point2(6000, -6000) }));
        var minimumU = RampGeometry.CreateLayout(new RampParameters(RampLayoutType.UShape, clearWidth: 1200, landingLength: 1400, flightGap: 400));
        RampPart turn = minimumU.Parts.Single(part => part.Path.Count == 4);
        double turnDepth = turn.RightRail.Max(point => point.X) - RampParameters.HandrailDiameter * .5 - turn.Path[0].X;
        Need(Math.Abs(turnDepth - 1400) < .001, "U-turn clear landing is smaller than 1400 after subtracting the rail radius");
        Need(2 * minimumU.Parameters.ClearWidth + minimumU.Parameters.FlightGap >= 2500, "U-turn span is smaller than Figure 4");
        var line = new[] { new Point2(0, 0), new Point2(20000, 0) };
        RampLayout route = RampGeometry.CreateLayout(custom, line);
        Need(Math.Abs(route.Parameters.Rise - 15500.0 / 12) < 1e-7, "Existing line does not derive rise from available run");
        RampLayout redundant = RampGeometry.CreateLayout(custom, new[] { line[0], new Point2(10000, 0), line[1] });
        Need(redundant.Parts.Count == route.Parts.Count && Math.Abs(redundant.Parameters.Rise - route.Parameters.Rise) < 1e-7,
            "Collinear vertex creates a spurious landing");
        RampLayout reversed = RampGeometry.CreateLayout(custom, line.Reverse().ToArray());
        Need(Math.Abs(reversed.Parameters.Rise - route.Parameters.Rise) < 1e-7, "Reverse changes path rise");
        CheckLayout(reversed);
        Need(Math.Abs(RampGeometry.CreateLayout(custom.WithRise(10), line).Parameters.Rise - route.Parameters.Rise) < 1e-7,
            "Existing route still depends on the old rise input");
        foreach (double total in new[] { 12000.0, 12000.001, 22500, 22500.001 })
            CheckLayout(RampGeometry.CreateLayout(custom, new[] { line[0], new Point2(total, 0) }));
        DrawingModel details = RampDetailGeometry.Create(minimumU.Parameters);
        Need(details.Texts.Any(text => text.Text.Contains("A–A")) && details.Texts.Any(text => text.Text.Contains("B–B")),
            "Missing identified post and mid-bay section views");
        foreach (double measurement in new[] { 40.0, 50, 70, 8, 100, 300, 700, 900, 1200 })
            Need(details.Dimensions.Any(d => Math.Abs(d.Measurement - measurement) < .001), "Missing detail dimension: " + measurement);
        Need(details.Dimensions.All(d => d.Scale == 5), "Detail annotations are not 1:5");
        CheckRailEnvelope(route);
        CheckPlanDimensionRows();
        CheckSquareLandings();
        CheckStairArrowMatch();
        RampRailingChecks.Run();
        RampProjectionChecks.Run();
        RampKerbChecks.Run();
        RampFloorChecks.Run();
        Console.WriteLine("PASS: " + cases + " ramp layouts; fixed 1:12, route-derived rise, collinear/reversed routes, 9m boundaries, U clearances, exact rail envelope and detail dimensions.");
    }

    private static void CheckSquareLandings()
    {
        foreach (bool kerb in new[] { true, false })
        foreach (double width in new[] { 1200.0, 1500 })
        {
            var template = new RampParameters(RampLayoutType.LShape, clearWidth: width, hasKerb: kerb);
            CheckSquareLanding(RampGeometry.CreateLayout(template));
            var custom = new RampParameters(RampLayoutType.UserPath, clearWidth: width, hasKerb: kerb);
            var corner = new Point2(2000000, -3000000);
            var path = new[] { corner - new Point2(7200, 5400), corner, corner + new Point2(-5400, 7200) };
            CheckSquareLanding(RampGeometry.CreateLayout(custom, path));
            CheckSquareLanding(RampGeometry.CreateLayout(custom, path.Reverse().ToArray()));
        }
    }

    private static void CheckSquareLanding(RampLayout layout)
    {
        RampPart turn = layout.Parts.Single(part => !part.Sloping && part.Path.Count == 3);
        Point2 center = turn.Path[1];
        Point2 x = (center - turn.Path[0]).Normalize();
        Point2 y = (turn.Path[2] - center).Normalize();
        double half = layout.Parameters.LandingLength * .5 + layout.Parameters.SideMargin;
        Point2[] corners = { center + (x + y) * half, center + (x - y) * half,
            center + (y - x) * half, center - (x + y) * half };
        Need(corners.All(corner => turn.Boundary.Any(point => (point - corner).Length < .001)),
            "The right-angle landing is missing one of the four square slab corners");
        double area = Math.Abs(turn.Boundary.Select((point, i) =>
        {
            Point2 a = point - center, b = turn.Boundary[(i + 1) % turn.Boundary.Count] - center;
            return a.X * b.Y - a.Y * b.X;
        }).Sum()) * .5;
        Need(Math.Abs(area - 4 * half * half) < .01, "The landing has projecting legs or does not fill the whole square");
        DrawingModel plan = RampGeometry.CreatePlan(layout);
        foreach (Point2 axis in new[] { x, y })
            Need(plan.Dimensions.Any(dim => Math.Abs(dim.Measurement - 2 * half) < .001
                && Math.Abs(Math.Cos(dim.Rotation) * axis.X + Math.Sin(dim.Rotation) * axis.Y) > 1 - 1e-8),
                "The square landing is missing a measured side on the plan");
    }

    private static void CheckPlanDimensionRows()
    {
        var straight = RampGeometry.CreatePlan(RampGeometry.CreateLayout(new RampParameters(RampLayoutType.Straight)));
        var rows = straight.Dimensions.Where(dim => Math.Abs(dim.Rotation) < .001)
            .GroupBy(dim => Math.Round(dim.Start.Y, 5)).OrderByDescending(row => row.Key).ToArray();
        Need(rows.Length == 2, "Straight plan does not have one chain and one overall length row");
        var chain = rows[0].OrderBy(dim => dim.Start.X).ToArray();
        Need(chain.Select(dim => Math.Round(dim.Measurement)).SequenceEqual(new[] { 1500.0, 7200, 1500 })
            && Math.Abs((chain[0].Second - chain[1].First).Length) < .001
            && Math.Abs((chain[1].Second - chain[2].First).Length) < .001
            && Math.Abs(rows[1].Single().Measurement - 10200) < .001,
            "Straight length dimensions do not share witnesses or cover both landings and the flight");

        var p = new RampParameters(RampLayoutType.UShape, clearWidth: 1200, flightGap: 650);
        var turn = RampGeometry.CreatePlan(RampGeometry.CreateLayout(p));
        foreach (double dimension in new[] { p.ClearWidth, p.LandingLength, p.FlightGap, p.FlightPitch + p.ClearWidth,
            p.FlightPitch + p.ClearWidth + 2 * p.SideMargin })
            Need(turn.Dimensions.Any(dim => Math.Abs(dim.Rotation - Math.PI * .5) < .001
                && Math.Abs(dim.Measurement - dimension) < .001), "Missing return plan width or slot: " + dimension);

        var angled = new RampParameters(RampLayoutType.UserPath);
        var path = new[] { new Point2(2000000, -3000000), new Point2(2010000, -3000000), new Point2(2016000, -2994000) };
        var layout = RampGeometry.CreateLayout(angled, path);
        var plan = RampGeometry.CreatePlan(layout);
        foreach (var flight in layout.Parts.Where(part => part.Sloping))
            Need(plan.Dimensions.Any(dim => Math.Abs(dim.Measurement - flight.Length) < .001
                && Math.Abs(Math.Sin(dim.Rotation - Math.Atan2(flight.Path[1].Y - flight.Path[0].Y,
                    flight.Path[1].X - flight.Path[0].X))) < .001), "An oblique flight lacks a true dimension in its own direction");
    }
    private static void CheckLayout(RampLayout layout)
    {
        Need(layout.Parts.Count >= 3 && !layout.Parts.First().Sloping && !layout.Parts.Last().Sloping, "Missing end landings");
        Need(layout.Parts.Where(p => p.Sloping).All(p => p.Length <= 9000.001 && p.Length > 0), "Flight exceeds 9m");
        Need(Math.Abs(layout.ActualSlopeDenominator - 12) < 1e-7, "Ramp slope is not exactly 1:12");
        for (int i = 1; i < layout.Parts.Count; i++)
            Need((layout.Parts[i - 1].Path.Last() - layout.Parts[i].Path.First()).Length < .001, "Route is disconnected");
        DrawingModel plan = RampGeometry.CreatePlan(layout), section = RampGeometry.CreateSection(layout);
        CheckPlanMarkings(layout, plan);
        Need(plan.Polylines.Count(poly => poly.LayerName == StairLayers.Railing && poly.RailingMember == RailingMemberType.Handrail) == 2,
            "Plan handrails must be two complete outlined components");
        Need(plan.Dimensions.Any(d => Math.Abs(d.Measurement - layout.Parameters.ClearWidth) < .001), "Missing clear width dimension");
        Need(section.Dimensions.Any(d => Math.Abs(d.Rotation - Math.PI * .5) < 1e-6
            && Math.Abs(d.Measurement - layout.Parameters.Rise) < .001), "Incorrect total rise dimension");
        PolylinePrimitive finish = section.Polylines.Single(p => p.LayerName == StairLayers.Finish);
        Need(Math.Abs(finish.Vertices.Last().Y - layout.Parameters.Rise) < .001, "Section ends at wrong elevation");
        var railingSurface = RampRailingSide.Create(layout, false).Surface;
        Need(finish.Vertices.SequenceEqual(railingSurface), "Developed section does not follow the plan railing route");
        for (int i = 1; i < finish.Vertices.Count; i++)
        {
            Point2 step = finish.Vertices[i] - finish.Vertices[i - 1];
            double slope = step.Y / step.X;
            Need(Math.Abs(slope) < 1e-7 || Math.Abs(slope - 1.0 / 12) < 1e-7, "A developed flight or landing has the wrong slope");
        }
        foreach (DrawingModel drawing in new[] { plan, section })
        {
            Need(drawing.Polylines.Where(poly => poly.LayerName == StairLayers.Railing).All(poly => poly.Closed && poly.GlobalWidth == 0),
                "Every railing member must be an individual closed zero-width outline");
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
    private static void CheckPlanMarkings(RampLayout layout, DrawingModel plan)
    {
        RampPart[] flights = layout.Parts.Where(part => part.Sloping).ToArray();
        PolylinePrimitive[] arrow = plan.Polylines.Where(poly => poly.LayerName == StairLayers.PlanAnnotation).ToArray();
        Need(arrow.Length == 3 && arrow.All(poly => poly.DrawOnTop && !poly.Closed), "Ramp must use the three Codex/New arrow components");
        Need(arrow[0].GlobalWidth == 0 && arrow[1].GlobalWidth == 45 && arrow[2].GlobalWidth == 45,
            "Ramp arrow stroke differs from the reference stair arrow");
        Need((arrow[0].Vertices.First() - flights.First().Path.First()).Length < .001
            && (arrow[0].Vertices.Last() - flights.Last().Path.Last()).Length < .001
            && (arrow[2].Vertices[1] - flights.Last().Path.Last()).Length < .001, "Arrow is disconnected or does not point uphill");
        Need(plan.Texts.Count(t => t.Text == "RAM DỐC i=8.33%") == flights.Length, "Missing reference-style percentage labels");
        Need(!plan.Lines.Any(line => line.LayerName == StairLayers.PlanVisible), "Old X symbol still appears on the ramp surface");
        var grooves = plan.Polylines.Where(poly => poly.LayerName == StairLayers.RampGrooves).ToArray();
        var assigned = new HashSet<PolylinePrimitive>();
        foreach (RampPart flight in flights)
        {
            Point2 start = flight.Path.First(), along = (flight.Path.Last() - start).Normalize();
            double halfWidth = layout.Parameters.ClearWidth * .5 + (layout.Parameters.HasKerb ? 0 : layout.Parameters.SideMargin);
            var stations = new List<double>();
            var ends = new[] { new List<double>(), new List<double>() };
            var sideContacts = new bool[2];
            foreach (var groove in grooves)
            {
                Point2[] local = groove.Vertices.Select(point => point - start)
                    .Select(point => new Point2(point.X * along.X + point.Y * along.Y,
                        point.X * -along.Y + point.Y * along.X)).ToArray();
                if (!local.All(point => point.X >= -.001 && point.X <= flight.Length + .001
                    && Math.Abs(point.Y) <= halfWidth + .001)) continue;
                Need(assigned.Add(groove), "Groove belongs to overlapping flights");
                Need(!groove.Closed && groove.GlobalWidth == 0 && (local.Length == 2 || local.Length == 3),
                    "A groove must be a zero-width complete V or one clipped branch");
                double station = local[0].X + Math.Abs(local[0].Y);
                Need(local.All(point => Math.Abs(point.X + Math.Abs(point.Y) - station) < .001),
                    "Chevron branches do not share an uphill apex");
                for (int i = 1; i < local.Length; i++)
                {
                    Point2 segment = local[i] - local[i - 1];
                    Need(segment.Length > .001 && Math.Abs(Math.Abs(segment.X) - Math.Abs(segment.Y)) < .001,
                        "Clipped groove lost its 45-degree angle or gained an artificial end connector");
                }
                if (local.Length == 3)
                    Need(Math.Abs(local[1].Y) < .001 && local[1].X > local[0].X && local[1].X > local[2].X,
                        "Chevron tip does not point uphill on the centerline");
                stations.Add(station);
                foreach (Point2 point in local)
                {
                    if (Math.Abs(point.Y + halfWidth) < .001) sideContacts[0] = true;
                    if (Math.Abs(point.Y - halfWidth) < .001) sideContacts[1] = true;
                    if (Math.Abs(point.X) < .001) ends[0].Add(point.Y);
                    if (Math.Abs(point.X - flight.Length) < .001) ends[1].Add(point.Y);
                }
            }
            Need(stations.Count > 0, "Groove marks are missing from an inclined flight");
            if (flight.Length >= RampParameters.GrooveMarkPitch)
                Need(sideContacts.All(touched => touched), "Chevron grooves do not touch the two actual slab edges");
            double previous = double.NaN;
            foreach (double station in stations.OrderBy(value => value))
            {
                if (!double.IsNaN(previous) && station - previous > .001)
                    Need(Math.Abs(station - previous - 150) < .001, "Groove pitch is not 150 mm");
                previous = station;
            }
            foreach (var end in ends)
            {
                Need(end.Any(value => value < 0) && end.Any(value => value > 0),
                    "Clipped grooves do not reach both sides of a flight end");
                double[] crossings = end.Concat(new[] { -halfWidth, halfWidth }).OrderBy(value => value).ToArray();
                for (int i = 1; i < crossings.Length; i++)
                    Need(crossings[i] - crossings[i - 1] <= 300.001, "Empty triangle remains at a flight end");
            }
        }
        Need(assigned.Count == grooves.Length, "Groove marks extend outside inclined flights");
    }
    private static void CheckStairArrowMatch()
    {
        RampLayout ramp = RampGeometry.CreateLayout(new RampParameters(RampLayoutType.Straight, rise: 1800));
        Point2 start = ramp.Parts.First(p => p.Sloping).Path.First(), end = ramp.Parts.Last(p => p.Sloping).Path.Last();
        DrawingModel stair = StairPlanGeometry.Create(new StairPlanParameters(StairPlanType.Straight, 1800, 20, 20,
            (end.X - start.X) / 19, ramp.Parameters.ClearWidth, 1500, 0, 900));
        var expected = stair.Polylines.Where(poly => poly.LayerName == StairLayers.PlanAnnotation).ToArray();
        var actual = RampGeometry.CreatePlan(ramp).Polylines.Where(poly => poly.LayerName == StairLayers.PlanAnnotation).ToArray();
        Point2 offset = start - new Point2(0, ramp.Parameters.ClearWidth * .5);
        Need(actual.Length == expected.Length, "Ramp and stair have different direction components");
        for (int i = 0; i < actual.Length; i++)
        {
            Need(actual[i].GlobalWidth == expected[i].GlobalWidth && actual[i].Vertices.Count == expected[i].Vertices.Count,
                "Ramp arrow differs from reference stair stroke or shape");
            for (int j = 0; j < actual[i].Vertices.Count; j++)
                Need((actual[i].Vertices[j] - expected[i].Vertices[j] - offset).Length < .001,
                    "Ramp does not share the reference stair arrow geometry across intermediate landings");
        }
        Console.WriteLine("PASS: Codex/New stair arrow parity, one uphill route through landings, uphill-pointing V-shaped grooves and percentage labels.");
    }
    private static void CheckRailEnvelope(RampLayout layout)
    {
        DrawingModel section = RampGeometry.CreateSection(layout);
        var finish = section.Polylines.Single(p => p.LayerName == StairLayers.Finish);
        var rails = section.Polylines.Where(p => p.LayerName == StairLayers.Railing && p.OccludesBackground).ToArray();
        Need(rails.Length == 2, "Missing two continuous rail heights");
        for (int h = 0; h < rails.Length; h++)
        for (int i = 1; i < finish.Vertices.Count; i++)
        {
            Point2 a = finish.Vertices[i - 1], b = finish.Vertices[i];
            Point2 mid = (a + b) * .5;
            var rail = rails[h];
            double expected = h == 0 ? 700 : 900;
            bool checkedSegment = false;
            double top = double.NegativeInfinity;
            for (int j = 0; j < rail.Vertices.Count; j++)
            {
                Point2 r0 = rail.Vertices[j], r1 = rail.Vertices[(j + 1) % rail.Vertices.Count];
                if (Math.Abs(r1.X - r0.X) < 1e-9 || mid.X < Math.Min(r0.X, r1.X) || mid.X > Math.Max(r0.X, r1.X)) continue;
                top = Math.Max(top, r0.Y + (mid.X - r0.X) * (r1.Y - r0.Y) / (r1.X - r0.X));
                checkedSegment = true;
            }
            Need(checkedSegment, "Rail profile is disconnected");
            Need(Math.Abs(top - mid.Y - expected) < 1e-6, "Rail upper surface has the wrong height above the finish");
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
