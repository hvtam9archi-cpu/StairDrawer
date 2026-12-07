using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RouteRailingGeometry
    {
        private const double StairHeight = 900;
        private const double StairMember = 20;
        private const double StairClearBelowHandrail = 100;
        private const double StairLowerClearance = 100;
        private const double StairPostSpacing = 560;
        private const double StairPicketSpacing = 120;
        private const double Tolerance = 1e-6;

        public static DrawingModel CreatePlan(RailingRoute route, RouteRailingStyle style)
        {
            var drawing = new DrawingModel();
            double[] posts = PostStations(route, style);
            bool ramp = style == RouteRailingStyle.Ramp;
            foreach (var bay in Bays(route, posts, style))
            {
                Append(drawing, RouteRailingOutline.Tube(route.Slice(bay.Start, bay.End), ramp ? RampParameters.InfillWidth : StairMember,
                    RailingMemberType.HorizontalRail));
                if (!ramp)
                    foreach (double position in Pickets(bay.Start, bay.End))
                        drawing.Polylines.Add(Square(route.At(position), route.TangentAt(position), StairMember, RailingMemberType.Picket));
            }
            for (int i = 0; i < posts.Length; i++)
            {
                Point2 center = route.At(posts[i]);
                if (ramp)
                {
                    drawing.Polylines.Add(RampRailingGeometry.RoundOutline(center, RampParameters.BaseDiameter, RailingMemberType.BasePlate));
                    drawing.Polylines.Add(RampRailingGeometry.RoundOutline(center, RampParameters.PostWidth, RailingMemberType.Post));
                }
                else drawing.Polylines.Add(Square(center, route.TangentAt(posts[i]), PostWidth(route.Closed, i, posts.Length, style),
                    RailingMemberType.Post));
            }

            var handrail = route.Segments.ToList();
            if (ramp && !route.Closed)
            {
                RailingRouteSegment first = handrail[0], last = handrail.Last();
                double extension = RampParameters.HandrailExtension + RampParameters.HandrailBendRadius;
                handrail.Insert(0, RailingRouteSegment.Line(first.Start - first.Tangent(0) * extension, first.Start));
                handrail.Add(RailingRouteSegment.Line(last.End, last.End + last.Tangent(1) * extension));
            }
            PolylinePrimitive[] grips = RouteRailingOutline.Tube(handrail, ramp ? RampParameters.HandrailDiameter : StairRailingDimensions.HandrailWidth,
                RailingMemberType.Handrail, route.Closed, ramp).ToArray();
            Append(drawing, grips);
            AddPlanMaterialNote(drawing, grips, route.Length, ramp);
            return drawing;
        }

        public static DrawingModel CreateElevation(RailingRoute route, RouteRailingStyle style)
        {
            var drawing = new DrawingModel();
            double[] posts = PostStations(route, style);
            var surface = Surface(route, 0, route.Length);
            drawing.Polylines.Add(new PolylinePrimitive(surface, false, StairLayers.SectionVisible));
            bool ramp = style == RouteRailingStyle.Ramp;
            double upper = ramp ? RampParameters.UpperHandrailHeight : StairHeight;
            double handrailWidth = ramp ? RampParameters.HandrailDiameter : StairRailingDimensions.HandrailWidth;
            if (ramp)
            {
                foreach (var bay in Bays(route, posts, style))
                {
                    var members = new RampRailingBay(SurfacePoint(route, bay.LeftPost), SurfacePoint(route, bay.RightPost),
                        Surface(route, bay.LeftPost, bay.RightPost), hasKerb: false);
                    if (members.ClearOpening <= 0)
                        throw new ArgumentException("Tuyến quá dốc để bố trí các thanh ngang lan can.");
                    Append(drawing, members.Members());
                }
            }
            else
            {
                foreach (var bay in Bays(route, posts, style))
                {
                    double lowerBar = StairLowerClearance + StairMember * .5;
                    double upperBar = StairHeight - StairRailingDimensions.HandrailWidth * .5 - StairClearBelowHandrail - StairMember * .5;
                    foreach (double level in new[] { lowerBar, upperBar })
                        drawing.Polylines.Add(RampRailingGeometry.TubeOutline(Surface(route, bay.Start, bay.End)
                            .Select(p => p + new Point2(0, level)).ToArray(), StairMember, RailingMemberType.HorizontalRail));
                    foreach (double position in Pickets(bay.Start, bay.End))
                        AddVerticalMember(drawing, route, position, StairMember, lowerBar + StairMember * .5,
                            upperBar - StairMember * .5, RailingMemberType.Picket);
                }
            }
            for (int i = 0; i < posts.Length; i++)
            {
                double post = posts[i];
                double width = PostWidth(route.Closed, i, posts.Length, style);
                AddVerticalMember(drawing, route, post, width, 0, upper - handrailWidth, RailingMemberType.Post);
                if (ramp)
                    AddVerticalMember(drawing, route, post, RampParameters.BaseDiameter, 0,
                        RampParameters.BaseThickness, RailingMemberType.BasePlate);
            }
            if (ramp && !route.Closed) Append(drawing, RampRailingGeometry.SectionHandrails(surface));
            else
            {
                if (ramp) AddDevelopedHandrail(drawing, surface, RampParameters.LowerHandrailHeight, handrailWidth);
                AddDevelopedHandrail(drawing, surface, upper, handrailWidth);
            }
            AddDimensions(drawing, route, ramp);
            AddMaterialNote(drawing, route, ramp);
            return drawing;
        }

        internal static double[] PostStations(RailingRoute route, RouteRailingStyle style)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            if (!Enum.IsDefined(typeof(RouteRailingStyle), style)) throw new ArgumentOutOfRangeException(nameof(style));
            bool ramp = style == RouteRailingStyle.Ramp;
            double footWidth = ramp ? RampParameters.BaseDiameter : StairRailingDimensions.TerminalPostWidth;
            double spacing = ramp ? RampParameters.MaximumPostSpacing : StairPostSpacing;
            double from = route.Closed ? 0 : footWidth * .5;
            double to = route.Length - from;
            if (to - from <= footWidth + Tolerance || route.Closed && route.Length <= 3 * footWidth)
                throw new ArgumentException("Tuyến quá ngắn để đặt chân trụ lan can.");

            var corners = new List<double> { from };
            for (int i = 1; i < route.Stations.Count - 1; i++)
            {
                double position = route.Stations[i];
                if (position - corners.Last() <= footWidth || to - position <= footWidth) continue;
                Point2 before = route.Segments[i - 1].Tangent(1), after = route.Segments[i].Tangent(0);
                if (RailingRouteSegment.Dot(before, after) < .99999) corners.Add(position);
            }
            corners.Add(to);
            if (route.Length / spacing > 2000 || corners.Count > 2000)
                throw new ArgumentException("Tuyến quá dài hoặc có quá nhiều góc; hãy chia thành các tuyến ngắn hơn.");
            var posts = new List<double> { from };
            for (int i = 1; i < corners.Count; i++)
            {
                double previous = corners[i - 1], length = corners[i] - previous;
                int count = Math.Max(1, (int)Math.Ceiling(length / spacing));
                if (route.Closed && corners.Count == 2) count = Math.Max(3, count);
                for (int division = 1; division <= count; division++) posts.Add(previous + length * division / count);
            }
            if (route.Closed) posts.RemoveAt(posts.Count - 1);
            for (int i = 0; i < (route.Closed ? posts.Count : posts.Count - 1); i++)
            {
                int next = (i + 1) % posts.Count;
                double width = ramp ? RampParameters.BaseDiameter : Math.Sqrt(2)
                    * (PostWidth(route.Closed, i, posts.Count, style) + PostWidth(route.Closed, next, posts.Count, style)) * .5;
                if ((route.At(posts[i]) - route.At(posts[next])).Length < width - Tolerance)
                    throw new ArgumentException("Chân trụ giao nhau tại góc hoặc cung cong; hãy nới rộng tuyến.");
            }
            return posts.ToArray();
        }

        private static IEnumerable<(double LeftPost, double RightPost, double Start, double End)> Bays(
            RailingRoute route, IReadOnlyList<double> posts, RouteRailingStyle style)
        {
            int count = posts.Count;
            for (int i = 0; i < (route.Closed ? count : count - 1); i++)
            {
                int next = (i + 1) % count;
                double left = posts[i], right = next == 0 ? route.Length : posts[next];
                double start = left + PostWidth(route.Closed, i, count, style) * .5;
                double end = right - PostWidth(route.Closed, next, count, style) * .5;
                if (end > start + Tolerance) yield return (left, right, start, end);
            }
        }

        private static double PostWidth(bool closed, int position, int count, RouteRailingStyle style)
        {
            if (style == RouteRailingStyle.Ramp) return RampParameters.PostWidth;
            return !closed && (position == 0 || position == count - 1) ? StairRailingDimensions.TerminalPostWidth : StairMember;
        }

        private static IEnumerable<double> Pickets(double from, double to)
        {
            double clear = to - from;
            double maximumGap = StairPicketSpacing - StairMember;
            int count = Math.Max(0, (int)Math.Ceiling((clear - maximumGap) / StairPicketSpacing));
            double gap = (clear - count * StairMember) / (count + 1);
            for (int i = 0; i < count; i++) yield return from + gap + StairMember * .5 + i * (gap + StairMember);
        }

        private static PolylinePrimitive Square(Point2 center, Point2 tangent, double width, RailingMemberType type)
        {
            Point2 half = tangent * (width * .5), side = RailingRouteSegment.Left(half);
            return new PolylinePrimitive(new[] { center - half - side, center + half - side, center + half + side, center - half + side },
                true, StairLayers.Railing, drawOnTop: true, railingMember: type);
        }

        private static void AddVerticalMember(DrawingModel drawing, RailingRoute route, double center, double width,
            double bottom, double top, RailingMemberType type)
        {
            var floor = Surface(route, center - width * .5, center + width * .5);
            drawing.Polylines.Add(new PolylinePrimitive(floor.Select(p => p + new Point2(0, bottom))
                .Concat(floor.AsEnumerable().Reverse().Select(p => p + new Point2(0, top))), true, StairLayers.Railing,
                drawOnTop: true, railingMember: type));
        }

        private static List<Point2> Surface(RailingRoute route, double from, double to)
        {
            var surface = new List<Point2> { SurfacePoint(route, from) };
            foreach (double station in route.IntermediateStations(from, to))
                surface.Add(SurfacePoint(route, station));
            surface.Add(SurfacePoint(route, to));
            return surface;
        }

        private static Point2 SurfacePoint(RailingRoute route, double station) => new Point2(station, route.FloorAt(station));

        private static void AddDevelopedHandrail(DrawingModel drawing, IReadOnlyList<Point2> surface, double height, double width)
        {
            var top = surface.Select(point => point + new Point2(0, height)).ToArray();
            var bottom = RampRailingGeometry.Offset(top, -width);
            drawing.Polylines.Add(new PolylinePrimitive(top.Concat(bottom.Reverse()), true, StairLayers.Railing,
                drawOnTop: true, railingMember: RailingMemberType.Handrail));
        }

        private static void AddDimensions(DrawingModel drawing, RailingRoute route, bool ramp)
        {
            int scale = StairSheetLayout.MinimumScale(route.Length + 1600,
                route.Stations.Max(route.FloorAt) - route.Stations.Min(route.FloorAt) + 1600);
            double below = route.Stations.Min(route.FloorAt) - 8 * scale;
            var start = SurfacePoint(route, 0); var end = SurfacePoint(route, route.Length);
            drawing.Dimensions.Add(new DimensionPrimitive(start, end, new Point2(0, below), 0, scale));
            foreach (double height in ramp ? new[] { RampParameters.LowerHandrailHeight, RampParameters.UpperHandrailHeight }
                : new[] { StairHeight })
                drawing.Dimensions.Add(new DimensionPrimitive(start, start + new Point2(0, height),
                    new Point2(ramp ? -450 - (height > RampParameters.LowerHandrailHeight ? 16 : 8) * scale : -8 * scale, 0),
                    Math.PI * .5, scale));
            string title = route.Closed ? "KHAI TRIỂN LAN CAN TUYẾN KÍN · HAI ĐẦU CÙNG TRẠM" : "KHAI TRIỂN LAN CAN THEO TUYẾN";
            drawing.Texts.Add(new TextPrimitive(new Point2(route.Length * .5, below - 8 * scale), title,
                2 * scale, 0, StairLayers.PlanText, TextAnchor.MiddleCenter));
        }

        private static void AddMaterialNote(DrawingModel drawing, RailingRoute route, bool ramp)
        {
            var end = SurfacePoint(route, route.Length);
            Point2 at = end + new Point2(ramp && !route.Closed ? RampParameters.HandrailExtension * .75 : 0,
                ramp ? RampParameters.UpperHandrailHeight : StairHeight);
            int scale = StairSheetLayout.MinimumScale(route.Length + 1600, 1600);
            double height = 2 * scale;
            var elbow = end + new Point2(Math.Max(460, 10 * scale), (ramp ? RampParameters.UpperHandrailHeight : StairHeight) + 4 * scale);
            drawing.Leaders.Add(new LeaderPrimitive(at, elbow, elbow + new Point2(3 * scale, 0), MaterialNote(ramp), height));
        }

        private static void AddPlanMaterialNote(DrawingModel drawing, IReadOnlyList<PolylinePrimitive> grips, double length, bool ramp)
        {
            Point2 at = grips.SelectMany(poly => poly.FlattenedVertices()).OrderByDescending(point => point.Y).First();
            int scale = StairSheetLayout.MinimumScale(length + 800, 1400);
            Point2 elbow = at + new Point2(6 * scale, 8 * scale);
            drawing.Leaders.Add(new LeaderPrimitive(at, elbow, elbow + new Point2(3 * scale, 0), MaterialNote(ramp), 2 * scale));
        }

        private static string MaterialNote(bool ramp) => ramp
                ? "INOX 304 · TAY VỊN Ø40×1.5\nTRỤ Ø50×2, ĐẾ Ø70×8, THANH NGANG Ø20×1.5"
                : "LAN CAN SẮT · TAY VỊN RỘNG 50\nTRỤ, NAN ĐỨNG VÀ THANH NGANG THEO MẪU CẦU THANG";

        private static void Append(DrawingModel drawing, IEnumerable<PolylinePrimitive> members)
        {
            foreach (var member in members) drawing.Polylines.Add(member);
        }
    }
}
