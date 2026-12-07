using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampRailingOrthographic
    {
        internal static IReadOnlyList<Point2> SampleSurface => new[] {
            new Point2(-400, 0), new Point2(0, 0), new Point2(1200, 100), new Point2(1600, 100) };
        internal const double PostCut = -365;
        internal const double BayCut = 600;

        internal static DrawingModel SampleElevation(RampParameters parameters = null)
        {
            var drawing = new DrawingModel();
            RampRailingGeometry.AddSectionRails(drawing, SampleSurface, hasKerb: parameters == null || parameters.HasKerb);
            return drawing;
        }

        // Slice the actual elevation members, never invent extra tubes from a separate cross-section template.
        internal static void AddCut(DrawingModel drawing, DrawingModel elevation, double station, double floor,
            Point2 origin, double plane, double sign, RampParameters parameters = null)
        {
            RampParameters p = parameters ?? new RampParameters(RampLayoutType.Straight);
            foreach (PolylinePrimitive member in elevation.Polylines)
            {
                if (!Slice(member, station, out double bottom, out double top)) continue;
                bottom -= floor; top -= floor;
                double center = plane + sign * (member.RailingMember == RailingMemberType.Handrail
                    ? RampParameters.HandrailDiameter * .5 : p.PostPlaneOffset);
                if (member.RailingMember == RailingMemberType.Handrail || member.RailingMember == RailingMemberType.HorizontalRail)
                {
                    bool grip = member.RailingMember == RailingMemberType.Handrail;
                    double diameter = grip ? RampParameters.HandrailDiameter : RampParameters.InfillWidth;
                    double wall = grip ? RampParameters.HandrailThickness : RampParameters.InfillThickness;
                    Point2 at = origin + new Point2(center, (bottom + top) * .5);
                    drawing.Polylines.Add(Ellipse(at, diameter, top - bottom, member.RailingMember));
                    drawing.Polylines.Add(Ellipse(at, diameter - 2 * wall, (top - bottom) * (diameter - 2 * wall) / diameter,
                        RailingMemberType.None));
                }
                else if (member.RailingMember == RailingMemberType.Post || member.RailingMember == RailingMemberType.BasePlate)
                {
                    double diameter = member.RailingMember == RailingMemberType.Post ? RampParameters.PostWidth : RampParameters.BaseDiameter;
                    Box(drawing, origin + new Point2(center - diameter * .5, bottom),
                        origin + new Point2(center + diameter * .5, top), member.RailingMember);
                    if (member.RailingMember == RailingMemberType.Post)
                        Box(drawing, origin + new Point2(center - diameter * .5 + RampParameters.PostThickness, bottom + RampParameters.BaseThickness),
                            origin + new Point2(center + diameter * .5 - RampParameters.PostThickness, top - RampParameters.PostThickness), RailingMemberType.None);
                }
                else if (member.RailingMember == RailingMemberType.Bracket)
                {
                    double grip = plane + sign * RampParameters.HandrailDiameter * .5;
                    // The front elevation shows the vertical leg; this view also reveals its transverse arm.
                    drawing.Polylines.Add(RampRailingGeometry.TubeOutline(new[] {
                        origin + new Point2(center, bottom + 4), origin + new Point2(grip, bottom + 4),
                        origin + new Point2(grip, top) }, 8, RailingMemberType.Bracket));
                }
            }
        }

        internal static bool Slice(PolylinePrimitive member, double x, out double bottom, out double top)
        {
            var crossings = new List<double>();
            IReadOnlyList<Point2> points = member.FlattenedVertices();
            for (int i = 0; i < points.Count; i++)
            {
                Point2 a = points[i], b = points[(i + 1) % points.Count];
                if (x < Math.Min(a.X, b.X) - 1e-7 || x > Math.Max(a.X, b.X) + 1e-7) continue;
                if (Math.Abs(b.X - a.X) < 1e-9)
                {
                    if (Math.Abs(x - a.X) < 1e-7) { crossings.Add(a.Y); crossings.Add(b.Y); }
                }
                else crossings.Add(a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X));
            }
            bottom = crossings.Count == 0 ? 0 : crossings.Min(); top = crossings.Count == 0 ? 0 : crossings.Max();
            return top - bottom > 1e-6;
        }

        private static PolylinePrimitive Ellipse(Point2 center, double width, double height, RailingMemberType type)
        {
            if (Math.Abs(width - height) < 1e-7) return RampRailingGeometry.RoundOutline(center, width, type);
            return new PolylinePrimitive(Enumerable.Range(0, 128).Select(i => center
                + new Point2(Math.Cos(i * Math.PI / 64) * width * .5, Math.Sin(i * Math.PI / 64) * height * .5)),
                true, StairLayers.Railing, drawOnTop: true, railingMember: type);
        }
        private static void Box(DrawingModel d, Point2 a, Point2 b, RailingMemberType type)
        {
            d.Polylines.Add(new PolylinePrimitive(new[] { a, new Point2(b.X, a.Y), b, new Point2(a.X, b.Y) },
                true, StairLayers.Railing, drawOnTop: true, railingMember: type));
        }

        internal static void AddSamplePlan(DrawingModel d, Point2 origin, RampParameters parameters = null)
        {
            RampParameters p = parameters ?? new RampParameters(RampLayoutType.Straight);
            double gripOffset = p.PostPlaneOffset - RampParameters.HandrailDiameter * .5;
            if (p.HasKerb)
                d.Polylines.Add(new PolylinePrimitive(new[] {
                    origin + new Point2(SampleSurface.First().X, -75), origin + new Point2(SampleSurface.Last().X, -75),
                    origin + new Point2(SampleSurface.Last().X, 75), origin + new Point2(SampleSurface.First().X, 75) }, true, StairLayers.RampKerb));
            var bays = RampRailingGeometry.CreateBays(SampleSurface, hasKerb: p.HasKerb);
            foreach (RampRailingBay bay in bays)
                d.Polylines.Add(RampRailingGeometry.TubeOutline(new[] {
                    origin + new Point2(bay.First.X + RampParameters.PostWidth * .5, 0),
                    origin + new Point2(bay.Last.X - RampParameters.PostWidth * .5, 0) }, RampParameters.InfillWidth));
            foreach (Point2 post in bays.Select(b => b.First).Concat(new[] { bays.Last().Last }))
            {
                Point2 at = origin + new Point2(post.X, 0);
                d.Polylines.Add(RampRailingGeometry.TubeOutline(new[] { at, at - new Point2(0, gripOffset) }, 8, RailingMemberType.Bracket));
                d.Polylines.Add(RampRailingGeometry.RoundOutline(at, RampParameters.BaseDiameter, RailingMemberType.BasePlate));
                d.Polylines.Add(RampRailingGeometry.RoundOutline(at, RampParameters.PostWidth, RailingMemberType.Post));
            }
            d.Polylines.Add(RampRailingGeometry.PlanHandrail(new[] {
                origin + new Point2(SampleSurface.First().X, -gripOffset), origin + new Point2(SampleSurface.Last().X, -gripOffset) }));
            foreach (double station in new[] { PostCut, BayCut })
            {
                Point2 at = origin + new Point2(station, 0);
                d.Polylines.Add(new PolylinePrimitive(new[] { at - new Point2(0, 110), at + new Point2(0, 100) }, false, StairLayers.SectionTrace));
                d.Texts.Add(new TextPrimitive(at - new Point2(0, 145), station == PostCut ? "A" : "B", 18, 0,
                    StairLayers.PlanText, TextAnchor.MiddleCenter));
                d.Texts.Add(new TextPrimitive(at + new Point2(0, 135), station == PostCut ? "A" : "B", 18, 0,
                    StairLayers.PlanText, TextAnchor.MiddleCenter));
            }
        }
    }
}
