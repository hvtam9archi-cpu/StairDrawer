using System;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RouteRailingChecks
{
    public static void Run()
    {
        const double r = 900;
        double quarter = Math.Tan(Math.PI / 8), major = Math.Tan(3 * Math.PI / 8);
        var gradedLine = new RailingRoute(new[] { new Point2(0, 0), new Point2(4200, 0) },
            elevations: new[] { 620.0, 970 });
        var tangent = new RailingRoute(new[] { new Point2(0, 0), new Point2(2000, 0), new Point2(2500, 500), new Point2(2500, 2100) },
            new[] { 0.0, quarter, 0, 0 }, elevations: new[] { 620.0, 620, 700, 780 });
        var openArc = new RailingRoute(new[] { new Point2(r, 0), new Point2(0, -r) }, new[] { major, 0 });
        var circle = new RailingRoute(new[] { new Point2(r, 0), new Point2(-r, 0) }, new[] { -1.0, -1 }, true);
        var box = new RailingRoute(new[] { new Point2(0, 0), new Point2(1100, 0), new Point2(1100, 1050), new Point2(0, 1050) },
            closed: true);

        foreach (RouteRailingStyle style in Enum.GetValues(typeof(RouteRailingStyle)))
        foreach (RailingRoute route in new[] { gradedLine, tangent, openArc, circle, box })
        {
            bool ramp = style == RouteRailingStyle.Ramp;
            var plan = RouteRailingGeometry.CreatePlan(route, style);
            var elevation = RouteRailingGeometry.CreateElevation(route, style);
            double[] stations = RouteRailingGeometry.PostStations(route, style);
            Need(plan.Polylines.Count(p => p.RailingMember == RailingMemberType.Post) == stations.Length
                && elevation.Polylines.Count(p => p.RailingMember == RailingMemberType.Post) == stations.Length,
                "Plan and developed views disagree on post count");
            Need(stations.Zip(stations.Skip(1), (a, b) => b - a).All(gap => gap <= (ramp ? 1200 : 560) + .001),
                "Post spacing exceeds the selected template's limit");
            if (route.Closed) Need(stations.Last() < route.Length && stations.Length >= 3, "Closed route duplicates its seam");
            Need(plan.Polylines.Where(p => p.RailingMember == RailingMemberType.Handrail).Count() == (route.Closed ? 2 : 1)
                && elevation.Polylines.Where(p => p.RailingMember == RailingMemberType.Handrail).Count() == (ramp ? 2 : 1),
                "Unexpected handrail outline topology");
            Need(plan.Polylines.Concat(elevation.Polylines).Where(p => p.LayerName == StairLayers.Railing)
                .All(p => p.Closed && p.GlobalWidth == 0 && p.FlattenedVertices().Count >= 3), "Railing members are not separate closed zero-width outlines");
            Need(plan.Leaders.Count == 1 && elevation.Leaders.Count == 1, "Material notes missing");
            Need(elevation.Dimensions.Any(d => Math.Abs(d.Measurement - route.Length) < .001),
                "Developed length does not equal the true plan length");
            if (route == tangent || route == openArc)
                Need(plan.Polylines.Single(p => p.RailingMember == RailingMemberType.Handrail).Bulges.Any(b => Math.Abs(b) > .001),
                    "An open curved handrail was approximated by chords");
            if (route == circle)
            {
                double half = ramp ? RampParameters.HandrailDiameter * .5 : StairRailingDimensions.HandrailWidth * .5;
                var grips = plan.Polylines.Where(p => p.RailingMember == RailingMemberType.Handrail).ToArray();
                foreach (double radius in new[] { r - half, r + half })
                    Need(grips.Any(p => p.FlattenedVertices().All(v => Math.Abs(v.Length - radius) < .001)
                        && p.Bulges.All(b => Math.Abs(b) > .01)), "Circle handrail edges lost concentric radii or true arcs");
            }

            if (route == gradedLine)
                Need(elevation.Polylines.Single(p => p.LayerName == StairLayers.SectionVisible).Vertices.Last().Y == 350
                    && elevation.Polylines.Where(p => p.RailingMember == RailingMemberType.Post).All(p =>
                    p.Vertices.Take(p.Vertices.Count / 2).All(v => Math.Abs(v.Y - route.FloorAt(v.X)) < .001)),
                    "The developed posts do not sit on the provided elevations");
        }
        Need(Math.Abs(openArc.Length - Math.PI * r * 1.5) < .001 && Math.Abs(circle.Length - Math.PI * r * 2) < .001,
            "Major arc or circle length reduced to a chord");
        Console.WriteLine("PASS: 20 standalone railing views; actual arc bulges, open/closed seams, shared post stations and graded post feet.");
    }

    private static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
