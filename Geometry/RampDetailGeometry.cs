using System;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // Geometry is 1:1 mm; detail dimensions use 1:5 annotation scale.
    internal static class RampDetailGeometry
    {
        public static DrawingModel Create(RampParameters p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var d = new DrawingModel();
            double half = p.ClearWidth * .5, deck = half + p.SideMargin;
            double radius = RampParameters.HandrailDiameter * .5;
            double upper = RampParameters.UpperHandrailHeight;
            double lower = RampParameters.LowerHandrailHeight;
            RampFloorAssembly.AddTransverse(d,p,new Point2(0,0),-deck,deck,p.HasKerb?-half:-deck,p.HasKerb?half:deck,0);
            DrawingModel reference = RampRailingOrthographic.SampleElevation(p);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                RampRailingOrthographic.AddCut(d, reference, RampRailingOrthographic.PostCut, 0, new Point2(0, 0), side * half, side, p);
                double edge = side * deck;
                RampFloorAssembly.AddKerbCross(d,p,new Point2(0,0),Math.Min(edge,edge-side*RampParameters.KerbWidth),
                    Math.Max(edge,edge-side*RampParameters.KerbWidth),0);
            }
            Horizontal(d, new Point2(-half, upper - radius), new Point2(half, upper - radius), 1070);
            AddGripHeights(d, new Point2(-half - radius, 0), -deck - 125, -deck - 235);
            double slabBottom = -p.TotalFloorThickness;
            double edgeRow = slabBottom - 100;
            Horizontal(d, new Point2(-deck, slabBottom), new Point2(deck, slabBottom), edgeRow - 100);
            Horizontal(d, new Point2(-deck, 0), new Point2(-half, 0), edgeRow);
            Horizontal(d, new Point2(half, 0), new Point2(deck, 0), edgeRow);
            if (p.HasKerb)
            {
                Vertical(d, new Point2(deck, 0), new Point2(deck, RampParameters.KerbHeight), deck + 95);
                Note(d, new Point2(half + p.PostPlaneOffset, 100), new Point2(deck + 300, 280),
                    "GỜ BTCT RỘNG 150, CAO 100\nĐẾ Ø70 ĐẶT GIỮA GỜ; CHỪA 40 MỖI BÊN", 12);
            }
            Vertical(d, new Point2(deck, slabBottom), new Point2(deck, -p.FinishBuildUp), deck + 95);
            double footX = half + p.PostPlaneOffset + RampParameters.BaseDiameter * .5;
            Vertical(d, new Point2(footX, p.SupportHeight), new Point2(footX, p.SupportHeight + RampParameters.BaseThickness),
                deck + 190);
            Label(d, new Point2(0, 1220), "MẶT CẮT A–A QUA TRỤ / LAN CAN INOX 304", 14);
            Note(d, new Point2(-half - radius, 900), new Point2(-deck - 300, 1390),
                "TAY VỊN Ø40×1.5; H=700/900\nINOX 304, HÀN MÀI NHẴN", 12);
            Label(d, new Point2(0, edgeRow - 190), p.HasKerb ? "GỜ BTCT 150×100 / ĐẾ VÀ TRỤ ĐẶT TRÊN GỜ" : "KHÔNG GỜ / ĐẾ VÀ TRỤ ĐẶT TRÊN MẶT DỐC; CHẮN THẤP 30", 12);

            // Wall grip: the 40 mm clearance is measured between the outside of the tube and the wall.
            double wall = deck + 1100;
            Box(d, wall, 0, wall + 100, 1000, StairLayers.Concrete);
            double grip = wall - RampParameters.WallClearance - radius;
            foreach (double height in new[] { lower, upper })
            {
                Point2 center = new Point2(grip, height - radius);
                d.Polylines.Add(RampRailingGeometry.RoundOutline(center, RampParameters.HandrailDiameter, RailingMemberType.Handrail));
                d.Polylines.Add(RampRailingGeometry.TubeOutline(new[] { center - new Point2(0, radius),
                    new Point2(center.X, height - 60), new Point2(wall, height - 60) }, 8, RailingMemberType.Bracket));
            }
            Point2 gripFace = new Point2(grip + radius, upper - radius);
            Horizontal(d, gripFace, new Point2(wall, upper - radius), 1070);
            AddGripHeights(d, new Point2(grip, 0), wall - 215, wall - 320);
            d.Lines.Add(new LinePrimitive(new Point2(grip - 80, 0), new Point2(wall, 0), StairLayers.Finish));
            Label(d, new Point2(wall, 1220), "TAY VỊN GẮN TƯỜNG / HỞ ≥40", 14);
            Note(d, new Point2(wall - 40 - radius, 660), new Point2(wall + 400, 550),
                "GÁ INOX 304 Ø8\nLIÊN KẾT VÀO TƯỜNG", 12);

            double elevationY = -2450;
            AppendElevation(d, p, new Point2(-half, elevationY));
            double planY = elevationY - p.TotalFloorThickness - 650;
            Point2 planOrigin = new Point2(-half, planY);
            AddPlan(d, planOrigin, p);
            Point2 bayOrigin = new Point2(wall + 1000, elevationY);
            RampFloorAssembly.AddTransverse(d,p,bayOrigin,-100,p.SideMargin,-100,p.HasKerb?0:p.SideMargin,1.0/12,50);
            RampFloorAssembly.AddKerbCross(d,p,bayOrigin,0,150,1.0/12);
            RampRailingOrthographic.AddCut(d, reference, RampRailingOrthographic.BayCut, 50, bayOrigin, 0, 1, p);
            AddBayCutDimensions(d, reference, bayOrigin, p);
            Label(d, bayOrigin + new Point2(50, 1250), "MẶT CẮT B–B GIỮA KHOANG", 14);
            Label(d, bayOrigin + new Point2(50, 1150), "MẶT DỐC 1:12 · THẤY " + p.InfillCount + " TIẾT DIỆN Ø20", 12);
            // A separate base plan identifies the round post and its foot cover, without inventing anchor capacity.
            Point2 baseAt = new Point2(bayOrigin.X, planY);
            double baseRadius = RampParameters.BaseDiameter * .5;
            double postRadius = RampParameters.PostWidth * .5;
            double kerbHalf = RampParameters.KerbWidth * .5;
            Label(d, baseAt + new Point2(0, 280), "MẶT BẰNG CHÂN TRỤ", 14);
            if (p.HasKerb)
            {
                Box(d, baseAt.X - kerbHalf, baseAt.Y - 130, baseAt.X + kerbHalf, baseAt.Y + 130, StairLayers.RampKerb);
                Horizontal(d, baseAt + new Point2(-kerbHalf, -130), baseAt + new Point2(kerbHalf, -130), planY - 295);
                Horizontal(d, baseAt + new Point2(-kerbHalf, -130), baseAt - new Point2(baseRadius, 0), planY - 200);
                Horizontal(d, baseAt + new Point2(baseRadius, 0), baseAt + new Point2(kerbHalf, -130), planY - 200);
            }
            d.Polylines.Add(RampRailingGeometry.RoundOutline(baseAt, RampParameters.BaseDiameter, RailingMemberType.BasePlate));
            d.Polylines.Add(RampRailingGeometry.RoundOutline(baseAt, RampParameters.PostWidth, RailingMemberType.Post));
            Horizontal(d, baseAt - new Point2(baseRadius, 0), baseAt + new Point2(baseRadius, 0), planY - 200, "Ø");
            Horizontal(d, baseAt - new Point2(postRadius, 0), baseAt + new Point2(postRadius, 0), planY + 170, "Ø");
            Note(d, baseAt + new Point2(35, 0), baseAt + new Point2(200, 100), "ĐẾ INOX 304 Ø70×8\n"
                + (p.HasKerb ? "ĐẶT GIỮA GỜ BTCT 150×100" : "ĐẶT TRÊN MẶT BẢN DỐC"), 12);
            Label(d, new Point2((wall - deck) * .5, planY - 570), "QCVN 10:2024/BXD · 2.2.3–2.2.4 · HÌNH 4–7 · ĐƠN VỊ mm", 14);
            Label(d, new Point2((wall - deck) * .5, planY - 640), "Tiết diện ống / bước trụ / cấu tạo chân là mẫu thiết kế; liên kết chịu lực theo kết cấu thực tế.", 12);
            return d;
        }

        internal static DrawingModel CreateElevation(RampParameters p)
        {
            var d = new DrawingModel();
            AppendElevation(d, p, new Point2(0, 0));
            return d;
        }

        internal static DrawingModel CreateProjectionComparison(RampParameters p)
        {
            DrawingModel d = CreateElevation(p), source = RampRailingOrthographic.SampleElevation(p);
            AddPlan(d, new Point2(0, -p.TotalFloorThickness - 650), p);
            foreach (double x in new[] { 3550.0, 4250 })
            {
                Point2 origin = new Point2(x, 0);
                bool post = x == 3550;
                double slope=post?0:1.0/12;
                RampFloorAssembly.AddTransverse(d,p,origin,-100,p.SideMargin,-100,p.HasKerb?0:p.SideMargin,slope,post?0:50);
                RampFloorAssembly.AddKerbCross(d,p,origin,0,150,slope);
                RampRailingOrthographic.AddCut(d, source, post ? RampRailingOrthographic.PostCut : RampRailingOrthographic.BayCut,
                    post ? 0 : 50, origin, 0, 1, p);
                Label(d, origin + new Point2(30, 1150), post ? "A–A: QUA TRỤ" : "B–B: GIỮA KHOANG", 24);
                Label(d, origin + new Point2(30, -p.TotalFloorThickness - 180),
                    post ? "TRỤ Ø50 / ĐẾ Ø70×8" : p.InfillCount + " THANH NGANG Ø20", 18);
                if (post) AddGripHeights(d, origin + new Point2(20, 0), origin.X - 150, origin.X - 250);
                else AddBayCutDimensions(d, source, origin, p);
            }
            return d;
        }

        private static void AddBayCutDimensions(DrawingModel d, DrawingModel source, Point2 origin, RampParameters p)
        {
            double radius = RampParameters.HandrailDiameter * .5;
            double upper = RampParameters.UpperHandrailHeight;
            double gripCenter = upper - radius * Math.Sqrt(1 + 1.0 / 144);
            AddGripHeights(d, origin + new Point2(radius, 0), origin.X - 150, origin.X - 250);
            Horizontal(d, origin + new Point2(0, gripCenter), origin + new Point2(2 * radius, gripCenter), origin.Y + 985, "Ø");
            const double bayRise = 50;
            var levels = source.Polylines.Where(poly => poly.RailingMember == RailingMemberType.HorizontalRail)
                .Select(poly => RampRailingOrthographic.Slice(poly, RampRailingOrthographic.BayCut, out double bottom, out double top)
                    ? new[] { bottom - bayRise, top - bayRise } : null)
                .Where(level => level != null).OrderBy(level => level[0]).ToArray();
            double barX = p.PostPlaneOffset, barRadius = RampParameters.InfillWidth * .5;
            double z = (levels[2][0] + levels[2][1]) * .5;
            Horizontal(d, origin + new Point2(barX - barRadius, z), origin + new Point2(barX + barRadius, z), origin.Y + z + 40, "Ø");
            double rightColumn = origin.X + p.SideMargin + 95;
            Vertical(d, origin + new Point2(barX, levels[0][1]), origin + new Point2(barX, levels[1][0]), rightColumn);
            Vertical(d, origin + new Point2(p.SideMargin, 0),
                origin + (p.HasKerb ? new Point2(p.SideMargin, RampParameters.KerbHeight) : new Point2(barX, levels[0][0])), rightColumn);
            Note(d, origin + new Point2(barX + barRadius, z), origin + new Point2(p.SideMargin + 210, z + 125),
                "THANH NGANG INOX 304\nỐNG Ø20×1.5", 12);
        }

        private static void AppendElevation(DrawingModel d, RampParameters p, Point2 o)
        {
            var surface = RampRailingOrthographic.SampleSurface.Select(point => point + o).ToArray();
            RampFloorAssembly.AddLongitudinal(d,p,surface,!p.HasKerb);
            RampRailingGeometry.AddSectionKerb(d, surface, p.HasKerb,p.FinishBuildUp);
            RampRailingGeometry.AddSectionRails(d, surface, hasKerb: p.HasKerb);
            Point2 top = new Point2(0, RampParameters.UpperHandrailHeight);
            Point2 extension = new Point2(RampParameters.HandrailExtension, 0);
            Point2[] breaks = new[] { surface[0] + top - extension }
                .Concat(surface.Select(point => point + top)).Concat(new[] { surface.Last() + top + extension }).ToArray();
            for (int i = 1; i < breaks.Length; i++)
                Horizontal(d, breaks[i - 1], breaks[i], o.Y + 1140);
            AddGripHeights(d, surface[0], surface[0].X - 550, surface[0].X - 650);
            Label(d, o + new Point2(600, 1330), "LAN CAN INOX / TRỤ TRÒN, THANH NGANG, TAY VỊN ĐẦU U", 14);
            Label(d, o + new Point2(600, 1260), "HAI TẦNG 700/900 · KÉO DÀI THẲNG 300 · U R100 · DỐC 1:12", 12);
            RampMaterialNotes.AddSection(d, surface, 28, parameters: p);
        }

        private static void AddPlan(DrawingModel d, Point2 origin, RampParameters p)
        {
            RampRailingOrthographic.AddSamplePlan(d, origin, p);
            var surface = RampRailingOrthographic.SampleSurface;
            var bays = RampRailingGeometry.CreateBays(surface, hasKerb: p.HasKerb);
            foreach (RampRailingBay bay in bays)
                Horizontal(d, origin + new Point2(bay.First.X, 0), origin + new Point2(bay.Last.X, 0), origin.Y - 260);
            double radius = RampParameters.HandrailDiameter * .5;
            double gripY = origin.Y - (p.PostPlaneOffset - radius);
            double extension = RampParameters.HandrailExtension + RampParameters.HandrailBendRadius + radius;
            Horizontal(d, new Point2(origin.X + surface.First().X - extension, gripY),
                new Point2(origin.X + surface.Last().X + extension, gripY), origin.Y - 355);
            Label(d, origin + new Point2(600, 230), "MẶT BẰNG LAN CAN / THẲNG HÀNG VỚI MẶT ĐỨNG", 14);
            Label(d, origin + new Point2(600, -440), "HAI TẦNG TAY VỊN TRÙNG HÌNH CHIẾU · THẤY THANH NGANG CAO NHẤT", 12);
        }

        private static void Box(DrawingModel d, double x0, double y0, double x1, double y1, string layer,
            RailingMemberType type = RailingMemberType.None)
        { d.Polylines.Add(new PolylinePrimitive(new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) },
            true, layer, railingMember: type)); }
        private static void Horizontal(DrawingModel d, Point2 a, Point2 b, double y, string prefix = "")
        { d.Dimensions.Add(new DimensionPrimitive(a, b, new Point2(a.X, y), 0, 5, textPrefix: prefix)); }
        private static void Vertical(DrawingModel d, Point2 a, Point2 b, double x)
        { d.Dimensions.Add(new DimensionPrimitive(a, b, new Point2(x, a.Y), Math.PI * .5, 5)); }
        private static void AddGripHeights(DrawingModel d, Point2 walking, double innerX, double outerX)
        {
            Vertical(d, walking, walking + new Point2(0, RampParameters.LowerHandrailHeight), innerX);
            Vertical(d, walking, walking + new Point2(0, RampParameters.UpperHandrailHeight), outerX);
        }
        private static void Label(DrawingModel d, Point2 at, string text, double size)
        { d.Texts.Add(new TextPrimitive(at, text, size, 0, StairLayers.PlanText, TextAnchor.MiddleCenter)); }
        private static void Note(DrawingModel d, Point2 target, Point2 text, string value, double size)
        { d.Leaders.Add(new LeaderPrimitive(target, text - new Point2(size * 2, 0), text, value, size)); }
    }
}
