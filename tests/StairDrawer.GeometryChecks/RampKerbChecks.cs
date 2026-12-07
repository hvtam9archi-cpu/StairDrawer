using System;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RampKerbChecks
{
    public static void Run()
    {
        foreach (bool hasKerb in new[] { true, false })
        foreach (RampLayoutType shape in Enum.GetValues(typeof(RampLayoutType)))
        {
            var p = new RampParameters(shape, hasKerb: hasKerb);
            var route = shape == RampLayoutType.UserPath ? new[] { new Point2(0,0), new Point2(9000,0),
                new Point2(9000,2000), new Point2(0,2000) } : null;
            RampLayout layout = RampGeometry.CreateLayout(p, route);
            Need(layout.Parameters.HasKerb == hasKerb, "Path-derived rise loses the kerb option");
            DrawingModel plan = RampGeometry.CreatePlan(layout), section = RampGeometry.CreateSection(layout), detail = RampDetailGeometry.Create(p);
            foreach (DrawingModel d in new[] { plan, section, detail })
                Need(d.Polylines.Any(poly => poly.LayerName == StairLayers.RampKerb || poly.LayerName == StairLayers.RampKerbCut) == hasKerb,
                    "Kerb choice is inconsistent between drawing views");
            var finish = section.Polylines.Single(poly => poly.LayerName == StairLayers.Finish).Vertices;
            double Floor(double x)
            {
                for (int i = 1; i < finish.Count; i++)
                    if (x <= finish[i].X || i == finish.Count - 1)
                        return finish[i-1].Y + (finish[i].Y-finish[i-1].Y)*(x-finish[i-1].X)/(finish[i].X-finish[i-1].X);
                throw new InvalidOperationException("Missing finished surface");
            }
            foreach (var poly in section.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Post || poly.RailingMember == RailingMemberType.BasePlate))
            {
                int count = poly.RailingMember == RailingMemberType.Post ? poly.Vertices.Count - 2 : poly.Vertices.Count / 2;
                foreach (Point2 foot in poly.Vertices.Take(count))
                    Need(Math.Abs(foot.Y - Floor(foot.X) - (hasKerb ? 100 : 0)) < .001,
                        "Post/base does not bear on the selected kerb top or finished deck");
            }
            foreach (var grip in section.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Handrail))
            {
                int index = section.Polylines.Where(poly => poly.RailingMember == RailingMemberType.Handrail).ToList().IndexOf(grip);
                for (int i = 1; i < finish.Count; i++)
                {
                    double station = (finish[i-1].X + finish[i].X) * .5;
                    RampRailingOrthographic.Slice(grip, station, out double bottom, out double top);
                    Need(Math.Abs(top - Floor(station) - (index == 0 ? 700 : 900)) < .001,
                        "Kerb option incorrectly raises the gripping rail above its 700/900 level");
                }
            }
            var source = RampRailingOrthographic.SampleElevation(p);
            var cross = new DrawingModel();
            RampRailingOrthographic.AddCut(cross, source, 600, 50, new Point2(0,0), 0, 1, p);
            var bars = cross.Polylines.Where(poly => poly.RailingMember == RailingMemberType.HorizontalRail).ToArray();
            Need(bars.Length == (hasKerb ? 6 : 7), "No-kerb barrier lacks its additional low tube");
            if (!hasKerb)
                Need(Math.Abs(bars.Min(poly => poly.Vertices.Min(v => v.Y)) - 30) < .001,
                    "The no-kerb barrier leaves an excessive opening below the lowest tube");
            if (shape == RampLayoutType.Straight && hasKerb)
            {
                var kerb = plan.Polylines.Where(poly => poly.LayerName == StairLayers.RampKerb)
                    .OrderByDescending(poly => poly.Vertices.Average(v => v.Y)).First();
                double low = kerb.Vertices.Min(v => v.Y), high = kerb.Vertices.Max(v => v.Y);
                Need(Math.Abs(high-low-150) < .001, "Kerb is not 150 mm wide");
                foreach (var foot in plan.Polylines.Where(poly => poly.RailingMember == RailingMemberType.BasePlate && poly.Vertices.Average(v => v.Y) > 0))
                    Need(Math.Abs(foot.Vertices.Min(v => v.Y)-low-40) < .001
                        && Math.Abs(high-foot.Vertices.Max(v => v.Y)-40) < .001, "Foot cover is not centered with 40 mm side bearing on the kerb");
            }
        }
        Need(RampParameters.KerbHeight >= RampParameters.MinimumKerbHeight, "Kerb is below Figure 6 minimum");
        Console.WriteLine("PASS: kerb on/off in all layouts/views; 150x100 kerb, centered 70mm feet with 40mm shoulders, posts on kerb top, 700/900 grip levels, and 30mm low barrier without kerb.");
    }
    private static void Need(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); }
}
