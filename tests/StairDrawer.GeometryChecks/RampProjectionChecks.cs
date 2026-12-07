using System;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RampProjectionChecks
{
    public static void Run()
    {
        foreach (RampLayoutType shape in new[] { RampLayoutType.Straight, RampLayoutType.LShape, RampLayoutType.UShape })
        foreach (double width in new[] { 1200.0, 1500 })
        {
            RampLayout layout = RampGeometry.CreateLayout(new RampParameters(shape, clearWidth: width, flightGap: 1700 - width));
            DrawingModel plan = RampGeometry.CreatePlan(layout), elevation = RampGeometry.CreateSection(layout);
            var planPosts = plan.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Post).ToList();
            int expectedBars = 0;
            foreach (bool left in new[] { true, false })
            {
                var side = RampRailingSide.Create(layout, left);
                expectedBars += side.Bays.Count;
                foreach (Point2 station in side.Bays.Select(b => b.First).Concat(new[] { side.Bays.Last().Last }))
                {
                    Point2 expected = side.At(station.X);
                    var found = planPosts.FirstOrDefault(poly => (Center(poly) - expected).Length < .001);
                    Need(found != null, "Plan post does not share an elevation station");
                    planPosts.Remove(found);
                    Need(Math.Abs(RampRailingSide.FloorAt(layout, expected) - station.Y) < .001, "Plan post is not grounded at its elevation level");
                }
                if (!left)
                {
                    double[] actual = elevation.Polylines.Where(p => p.RailingMember == RailingMemberType.Post)
                        .Select(p => (p.Vertices.Min(v => v.X) + p.Vertices.Max(v => v.X)) * .5).OrderBy(x => x).ToArray();
                    double[] expected = side.Bays.Select(b => b.First.X).Concat(new[] { side.Bays.Last().Last.X }).OrderBy(x => x).ToArray();
                    Need(actual.Length == expected.Length && actual.Zip(expected, (a,b) => Math.Abs(a-b) < .001).All(ok => ok),
                        "Developed elevation has different post stations from the right plan railing");
                }
            }
            Need(planPosts.Count == 0, "Extra plan-only posts remain");
            Need(plan.Polylines.Count(p => p.RailingMember == RailingMemberType.HorizontalRail) == expectedBars,
                "Plan includes a phantom top guard tube or omits the visible horizontal infill");
            if (shape == RampLayoutType.Straight && Math.Abs(width - layout.Parameters.LandingLength) < .001)
            {
                var planRail = plan.Polylines.First(p => p.RailingMember == RailingMemberType.Handrail).FlattenedVertices();
                var frontRail = elevation.Polylines.First(p => p.RailingMember == RailingMemberType.Handrail).FlattenedVertices();
                Need(Math.Abs(planRail.Min(p => p.X) - frontRail.Min(p => p.X)) < .001
                    && Math.Abs(planRail.Max(p => p.X) - frontRail.Max(p => p.X)) < .001,
                    "Plan projection truncates the U end compared with the front elevation");
            }
        }
        DrawingModel source = RampRailingOrthographic.SampleElevation();
        var postCut = new DrawingModel();
        RampRailingOrthographic.AddCut(postCut, source, RampRailingOrthographic.PostCut, 0, new Point2(0,0), 0, 1);
        Need(Count(postCut, RailingMemberType.Post) == 1 && Count(postCut, RailingMemberType.BasePlate) == 1
            && Count(postCut, RailingMemberType.Handrail) == 2 && Count(postCut, RailingMemberType.Bracket) == 2
            && Count(postCut, RailingMemberType.HorizontalRail) == 0, "A-A invents infill sections inside the post cut");
        var bayCut = new DrawingModel();
        RampRailingOrthographic.AddCut(bayCut, source, RampRailingOrthographic.BayCut, 50, new Point2(0,0), 0, 1);
        Need(Count(bayCut, RailingMemberType.Post) == 0 && Count(bayCut, RailingMemberType.BasePlate) == 0
            && Count(bayCut, RailingMemberType.Handrail) == 2 && Count(bayCut, RailingMemberType.HorizontalRail) == 6,
            "B-B does not cut the two gripping tubes and six horizontal tubes");
        foreach (RailingMemberType type in new[] { RailingMemberType.Handrail, RailingMemberType.HorizontalRail })
        {
            var original = source.Polylines.Where(p => p.RailingMember == type
                && RampRailingOrthographic.Slice(p, 600, out double bottom, out double top)).ToArray();
            var sections = bayCut.Polylines.Where(p => p.RailingMember == type).ToList();
            foreach (var member in original)
            {
                RampRailingOrthographic.Slice(member, 600, out double bottom, out double top);
                var section = sections.FirstOrDefault(p => Math.Abs(p.Vertices.Min(v => v.Y) - bottom + 50) < .001
                    && Math.Abs(p.Vertices.Max(v => v.Y) - top + 50) < .001);
                Need(section != null, "Section levels or outside dimensions differ from the actual elevation slice");
                double diameter = type == RailingMemberType.Handrail ? 40 : 20;
                Need(Math.Abs(section.Vertices.Max(v => v.X) - section.Vertices.Min(v => v.X) - diameter) < .001,
                    "Round tube diameter is incorrect in the transverse section");
                Need(top - bottom > diameter, "Inclined tube cut incorrectly uses a flat circular silhouette");
                sections.Remove(section);
            }
            Need(sections.Count == 0, "Section has tubes absent from the elevation");
        }
        var samplePlan = new DrawingModel();
        RampRailingOrthographic.AddSamplePlan(samplePlan, new Point2(0,0));
        var planGrip = samplePlan.Polylines.Single(p => p.RailingMember == RailingMemberType.Handrail).FlattenedVertices();
        var frontGrip = source.Polylines.First(p => p.RailingMember == RailingMemberType.Handrail).FlattenedVertices();
        Need(Math.Abs(planGrip.Min(p => p.X) - frontGrip.Min(p => p.X)) < .001
            && Math.Abs(planGrip.Max(p => p.X) - frontGrip.Max(p => p.X)) < .001, "Sample plan and elevation U extents do not align");
        Console.WriteLine("PASS: shared plan/elevation post stations, grounded L/U corners, full U projections, A-A post and B-B six-tube sections with matching true cut levels.");
    }
    private static int Count(DrawingModel d, RailingMemberType type) => d.Polylines.Count(p => p.RailingMember == type);
    private static Point2 Center(PolylinePrimitive p) => new Point2((p.Vertices.Min(v => v.X) + p.Vertices.Max(v => v.X)) * .5,
        (p.Vertices.Min(v => v.Y) + p.Vertices.Max(v => v.Y)) * .5);
    private static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
