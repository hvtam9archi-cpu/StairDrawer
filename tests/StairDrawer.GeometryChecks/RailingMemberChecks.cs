using System;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RailingMemberChecks
{
    public static void Run()
    {
        var members = new[] {
            Box(0, 0, 40, 900, RailingMemberType.Post),
            Box(-100, 680, 500, 700, RailingMemberType.HorizontalRail)
        };
        var model = new DrawingModel();
        RailingOutlineGeometry.Append(model, members, true);
        Need(model.Polylines.Count == 2 && model.Wipeouts.Count == 2, "Touching members were Boolean-joined or split");
        foreach (var member in members)
            Need(model.Polylines.Any(p => p.RailingMember == member.RailingMember && p.Vertices.SequenceEqual(member.Vertices)
                && p.Closed && p.GlobalWidth == 0), "Individual member outline was changed by visibility handling");
        bool rejected = false;
        try { new PolylinePrimitive(new[] { new Point2(0, 0), new Point2(100, 0) }, false, StairLayers.Railing, 30); }
        catch (ArgumentException) { rejected = true; }
        Need(rejected, "Railing model accepts a nonzero polyline Width");
        int checkedFeet = 0;
        foreach (bool reverse in new[] { false, true })
        foreach (double finish in new[] { 5.0, 20, 100 })
        {
            var p = new StairSectionParameters(StairPlanType.Straight, 3600, 20, 20, 250, 1000, 120, finish,
                true, StairRailingType.Iron, 900, sectionCut: new StairCutSelection(.5, reverse));
            var stair = StairSectionGeometry.Create(p);
            Need(stair.Polylines.Where(poly => poly.LayerName == StairLayers.Railing).All(poly => poly.Closed && poly.GlobalWidth == 0),
                "Stair railings contain open fragments or width strokes");
            var posts = stair.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Post).ToArray();
            Need(posts.Length > 3, "Stair main posts lost their identities");
            foreach (var post in posts)
            {
                foreach (Point2 vertex in new[] { post.Vertices[1], post.Vertices[2] })
                {
                    double x = reverse ? -vertex.X : vertex.X;
                    // Read just inside the post face at the exact riser/landing boundary.
                    double center = post.Vertices.Average(v => reverse ? -v.X : v.X);
                    double probe = x + Math.Sign(center - x) * 1e-5;
                    double elevation = probe >= 4750 ? 3600 + finish
                        : (Math.Floor(probe / 250) + 1) * 180 + finish;
                    Need(Math.Abs(vertex.Y - elevation) < 1e-6, "Stair post foot straddles a riser or floats above its tread");
                }
                checkedFeet++;
            }
            Need(stair.Polylines.Any(poly => poly.RailingMember == RailingMemberType.Picket)
                && stair.Polylines.Any(poly => poly.RailingMember == RailingMemberType.HorizontalRail),
                "Stair infill and rails were merged into anonymous chains");
        }
        Console.WriteLine("PASS: distinct zero-width member outlines, no Boolean joining, and " + checkedFeet + " stair post feet seated on finished treads/landings.");
    }
    private static PolylinePrimitive Box(double x0, double y0, double x1, double y1, RailingMemberType type) =>
        new PolylinePrimitive(new[] { new Point2(x0,y0), new Point2(x1,y0), new Point2(x1,y1), new Point2(x0,y1) },
            true, StairLayers.Railing, railingMember: type);
    private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
