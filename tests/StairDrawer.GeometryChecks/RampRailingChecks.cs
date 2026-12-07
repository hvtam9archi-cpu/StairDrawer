using System;
using System.Diagnostics;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RampRailingChecks
{
    public static void Run()
    {
        int cases = 0;
        foreach (double run in new[] { 60.0, 120, 560, 1199, 1200, 1201, 2400, 9000 })
        foreach (double slope in new[] { 0.0, 1.0 / 12 })
        {
            var bay = new RampRailingBay(new Point2(12000, 300), new Point2(12000 + run, 300 + slope * run));
            var members = bay.Members();
            Need(members.Count == 6 && members.All(member => member.RailingMember == RailingMemberType.HorizontalRail),
                "Photo reference must have horizontal round infill, without vertical pickets");
            Need(bay.ClearOpening > 0 && bay.ClearOpening < 100, "Horizontal infill clear gap exceeds the selected 100 mm limit");
            double previous = RampParameters.KerbHeight;
            foreach (var member in members)
            {
                Point2 a = member.Vertices[0], b = member.Vertices[1], c = member.Vertices[2];
                double normalThickness = Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) / (b - a).Length;
                Need(Math.Abs(normalThickness - 20) < 1e-6, "Horizontal tube is not 20 mm normal to the incline");
                Need(Math.Abs(a.X - bay.First.X - 25) < 1e-7 && Math.Abs(b.X - bay.Last.X + 25) < 1e-7,
                    "Horizontal tube does not meet the two post faces");
                Need(Math.Abs(a.Y - bay.SurfaceAt(a.X) - previous - bay.ClearOpening) < 1e-6,
                    "Horizontal tube openings are not evenly distributed");
                previous = c.Y - bay.SurfaceAt(c.X);
            }
            cases++;
        }
        var profile = new[] { new Point2(0, 0), new Point2(1400, 0), new Point2(10400, 750), new Point2(11800, 750) };
        var bays = RampRailingGeometry.CreateBays(profile);
        Need(Math.Abs(bays[0].First.X - 35) < 1e-9 && Math.Abs(bays.Last().Last.X - 11765) < 1e-9,
            "End foot covers extend beyond the slab");
        Need(bays.All(b => b.Last.X - b.First.X <= 1200.001), "Main post pitch exceeds 1200 mm");
        Need(bays.Any(b => Math.Abs(b.First.X - 1400) < 1e-7) && bays.Any(b => Math.Abs(b.First.X - 10400) < 1e-7),
            "Missing main posts at changes between landings and slopes");
        var drawing = new DrawingModel();
        RampRailingGeometry.AddSectionRails(drawing, profile);
        Need(drawing.Wipeouts.Count == 2 && drawing.Polylines.Count(p => p.OccludesBackground) == 2,
            "Gripping rails do not mask the members behind them");
        Need(drawing.Polylines.All(p => p.GlobalWidth == 0 && p.Closed), "Railing contains fragments or width strokes");
        var grips = drawing.Polylines.Where(p => p.RailingMember == RailingMemberType.Handrail).ToArray();
        Need(grips.Length == 2, "Two continuous bent grip members are required");
        foreach (double end in new[] { -400.0, 12200 })
        {
            Point2[] upperJoint = grips[1].Vertices.Where(point => Math.Abs(Math.Abs(point.X - end) - 20) < 1e-6).ToArray();
            Need(upperJoint.Length == 2 && upperJoint.All(point => grips[0].Vertices.Any(other => (other - point).Length < 1e-6)),
                "Upper and lower handrails do not join at the U end");
        }
        var posts = drawing.Polylines.Where(p => p.RailingMember == RailingMemberType.Post).ToArray();
        var bases = drawing.Polylines.Where(p => p.RailingMember == RailingMemberType.BasePlate).ToArray();
        Need(posts.Length == bays.Count + 1 && bases.Length == posts.Length, "Missing round main posts or individual foot covers");
        Need(drawing.Polylines.All(p => p.RailingMember != RailingMemberType.Picket)
            && drawing.Polylines.Count(p => p.RailingMember == RailingMemberType.HorizontalRail) == bays.Count * 6,
            "Horizontal tubes were merged or vertical pickets remain");
        foreach (var member in posts.Concat(bases))
        {
            Need(Math.Abs(member.Vertices.Max(p => p.X) - member.Vertices.Min(p => p.X)
                - (member.RailingMember == RailingMemberType.Post ? 50 : 70)) < 1e-6, "Incorrect post or base diameter in elevation");
            foreach (Point2 foot in member.Vertices.Take(member.RailingMember == RailingMemberType.Post ? member.Vertices.Count - 2 : member.Vertices.Count / 2))
            {
                double expected = (foot.X < 1400 ? 0 : foot.X < 10400 ? (foot.X - 1400) / 12 : 750) + 100;
                Need(Math.Abs(foot.Y - expected) < 1e-7, "Post or base foot is not seated on the kerb top");
            }
        }
        foreach (bool hasKerb in new[] { true, false })
            CheckDetailDimensions(new RampParameters(RampLayoutType.Straight, hasKerb: hasKerb));
        DrawingModel detail = RampDetailGeometry.Create(new RampParameters(RampLayoutType.Straight));
        Need(detail.Leaders.Count >= 7 && detail.Leaders.All(l => l.Text.Contains("INOX 304") || l.Text.Contains("BTCT")
            || (l.Text.Contains("TẠO DỐC") && l.Text.Contains("HỒ SƠ THIẾT KẾ"))), "Material leader is missing or unspecified");
        var timer = Stopwatch.StartNew();
        RampLayout longRamp = RampGeometry.CreateLayout(new RampParameters(RampLayoutType.Straight, rise: 100000.0 / 12));
        DrawingModel longSection = RampGeometry.CreateSection(longRamp);
        Need(longSection.Polylines.Count > 600, "100m section lost its separate horizontal tubes");
        Console.WriteLine("PASS: " + cases + " stainless horizontal panels, 20mm tubes, 50mm posts, 70x8 feet, joined R100 U ends and material leaders; 100m ramp in "
            + timer.ElapsedMilliseconds + "ms (" + longSection.Polylines.Count + " outlines).");
    }
    private static void CheckDetailDimensions(RampParameters p)
    {
        DrawingModel detail = RampDetailGeometry.Create(p);
        foreach (double diameter in new[] { 20, 40, 50, 70 })
            Need(detail.Dimensions.Any(d => d.TextPrefix == "Ø" && Math.Abs(d.Measurement - diameter) < .001),
                "Missing round-member diameter DIM " + diameter);
        foreach (double measurement in new[] { 8, 700, 900, p.HasKerb ? 100 : 30, p.SlabThickness })
            Need(detail.Dimensions.Any(d => d.TextPrefix.Length == 0 && Math.Abs(d.Rotation - Math.PI / 2) < .001
                && Math.Abs(d.Measurement - measurement) < .001), "Missing railing vertical DIM " + measurement);
        var rows = detail.Dimensions.Where(d => d.Rotation == 0).GroupBy(d => d.LinePoint.Y)
            .Select(row => row.OrderBy(d => d.Start.X).ToArray()).ToArray();
        Need(rows.Any(row => IsChain(row, 300, 400, 1200, 400, 300)), "Elevation running dimensions are not on one aligned row");
        Need(rows.Any(row => IsChain(row, 365, 1200, 365)), "Plan post spacing dimensions are not on one aligned row");
        if (p.HasKerb)
            Need(rows.Any(row => IsChain(row, 40, 70, 40)), "Base shoulders and diameter do not form an aligned chain");
    }

    private static bool IsChain(DimensionPrimitive[] row, params double[] sizes) => row.Length == sizes.Length
        && row.Zip(sizes, (dim, size) => Math.Abs(dim.Measurement - size) < .001).All(matches => matches)
        && row.Skip(1).Zip(row, (next, prior) => (next.Start - prior.End).Length < .001).All(touches => touches);

    private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
