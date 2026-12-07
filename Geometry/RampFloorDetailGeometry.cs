using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampFloorDetailGeometry
    {
        private const double SampleRise = 100;
        private const double SampleRun = 1200;
        private const double SampleLanding = 300;
        private const double DimOffset = 105;

        internal static IReadOnlyList<Point2> SampleSurface => new[] {
            new Point2(0, 0), new Point2(SampleLanding, 0),
            new Point2(SampleLanding + SampleRun, SampleRise), new Point2(2 * SampleLanding + SampleRun, SampleRise) };

        public static DrawingModel Create(RampParameters p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var d = new DrawingModel();
            var surface = SampleSurface;
            RampFloorAssembly.AddLongitudinal(d, p, surface, true);
            Title(d, new Point2(900, 1000), "CHI TIẾT CẤU TẠO SÀN DỐC · HÌNH HỌC 1:1 mm · DIM 1:5");
            Title(d, new Point2(900, 800), "C–C: MẶT CẮT DỌC GIỮA LỐI ĐI · i=1:12");
            Label(d, new Point2(900, 700), "Trích 300 mm mỗi đầu chiếu nghỉ và 1200 mm phần dốc", 22);
            var along = new Point2(SampleRun, SampleRise).Normalize();
            var normal = new Point2(-along.Y,along.X);
            Point2 at = new Point2(900,50);
            double depth = 0;
            var layers = new List<Tuple<double,string>> {
                Tuple.Create(p.FinishThickness, p.FloorFinish == RampFloorFinish.RoughStone
                    ? "ĐÁ HOÀN THIỆN NHÁM CHỐNG TRƯỢT, DÀY 20" : "VỮA XI MĂNG HOÀN THIỆN NHÁM CHỐNG TRƯỢT, DÀY 20") };
            if (p.BeddingThickness > 0) layers.Add(Tuple.Create(p.BeddingThickness, "VỮA XI MĂNG LÓT, DÀY 20; LIÊN KẾT ĐẦY MẶT"));
            for (int i=0; i<layers.Count; i++)
            {
                double thickness = layers[i].Item1;
                Point2 a = at-normal*depth, b=at-normal*(depth+thickness);
                // Keep the two 20 mm labels apart while measuring each finish normal to the slope.
                d.Dimensions.Add(new DimensionPrimitive(a,b,at-along*(240+i*120),Math.Atan2(normal.Y,normal.X),5));
                Note(d, at+along*360-normal*(depth+thickness*.5), new Point2(2300,600-i*210), layers[i].Item2);
                depth += thickness;
            }
            double baseY = RampFloorAssembly.BaseTop(p,surface);
            double factor = 1 / along.X;
            Note(d,new Point2(1200,(75-p.FinishBuildUp*factor+baseY)*.5),new Point2(2300,600-layers.Count*210),
                "PHẦN TẠO DỐC, CHIỀU DÀY TĂNG DẦN\nVẬT LIỆU / LIÊN KẾT THEO HỒ SƠ THIẾT KẾ");
            Note(d,new Point2(1200,baseY-p.SlabThickness*.5),new Point2(2300,600-(layers.Count+1)*210),
                "SÀN NỀN BTCT NẰM NGANG, DÀY " + F(p.SlabThickness) + "\nCỐT THÉP / MÁC BÊ TÔNG THEO HỒ SƠ KẾT CẤU");
            double concreteBottom = baseY - p.SlabThickness;
            Vertical(d, new Point2(0, concreteBottom), p.SlabThickness, -DimOffset);
            Dim(d, surface[0], surface[2], new Point2(-2 * DimOffset, 0), Math.PI * .5);
            HorizontalChain(d, concreteBottom - DimOffset, surface);
            HorizontalChain(d, concreteBottom - 2 * DimOffset,
                new[] { new Point2(surface[0].X, concreteBottom), new Point2(surface[3].X, concreteBottom) });

            Point2 cross = new Point2(900,-1400);
            double half=p.ClearWidth*.5, deck=half+p.SideMargin;
            const double crossRise = SampleRise;
            RampFloorAssembly.AddTransverse(d,p,cross,-deck,deck,p.HasKerb?-half:-deck,p.HasKerb?half:deck,0,crossRise);
            Title(d,cross+new Point2(0,550),"D–D: MẶT CẮT NGANG CHIẾU NGHỈ TRÊN +100 / SÀN NỀN NGANG");
            foreach (double side in new[] {-1.0,1.0})
            {
                double edge=side*deck, post=side*(half+p.PostPlaneOffset);
                RampFloorAssembly.AddKerbCross(d,p,cross,Math.Min(edge,edge-side*RampParameters.KerbWidth),
                    Math.Max(edge,edge-side*RampParameters.KerbWidth),0);
                MemberBox(d,cross+new Point2(post-35,p.SupportHeight),cross+new Point2(post+35,p.SupportHeight+8),RailingMemberType.BasePlate);
                MemberBox(d,cross+new Point2(post-25,p.SupportHeight),cross+new Point2(post+25,p.SupportHeight+220),RailingMemberType.Post);
                // Inner tube faces make the hollow Ø50x2 section explicit; the post is shown shortened.
                MemberBox(d,cross+new Point2(post-23,p.SupportHeight+8),cross+new Point2(post+23,p.SupportHeight+218),RailingMemberType.None);
            }
            var widthStations = new[] { cross + new Point2(-deck, p.SupportHeight), cross - new Point2(half, 0),
                cross + new Point2(half, 0), cross + new Point2(deck, p.SupportHeight) };
            HorizontalChain(d, cross.Y + 355, widthStations);
            HorizontalChain(d, cross.Y + 460, new[] { widthStations[0], widthStations[3] });
            double bottom=-p.TotalFloorThickness-crossRise;
            double layerDimX = cross.X - deck - DimOffset;
            double finishBottom = -p.FinishBuildUp;
            Vertical(d, cross + new Point2(-deck, bottom), p.SlabThickness, layerDimX);
            Vertical(d, cross + new Point2(-deck, finishBottom - crossRise), crossRise, layerDimX);
            Point2 finishEdge = cross + new Point2(p.HasKerb ? -half : -deck, finishBottom);
            Vertical(d, finishEdge, p.FinishBuildUp, layerDimX);
            Dim(d, cross + new Point2(-deck, bottom), finishEdge + new Point2(0, p.FinishBuildUp),
                new Point2(layerDimX - DimOffset, cross.Y), Math.PI * .5);
            Point2 rightFoot=cross+new Point2(half+p.PostPlaneOffset,p.SupportHeight+8);
            Note(d,rightFoot,cross+new Point2(deck+450,270),"TRỤ INOX 304 Ø50×2 (VẼ CẮT NGẮN)\nĐẾ Ø70×8; NEO VÀO BTCT THEO HỒ SƠ KẾT CẤU");
            if(p.HasKerb)
            {
                Vertical(d, cross + new Point2(deck, 0), RampParameters.KerbHeight, cross.X + deck + DimOffset);
                Note(d,cross+new Point2(half+75,50),cross+new Point2(deck+450,-170),"GỜ BTCT 150×100 TÍNH TỪ MẶT LỐI ĐI\nĐẾ ĐẶT GIỮA GỜ; LIÊN KẾT CHÂN GỜ THEO HỒ SƠ KẾT CẤU");
            }
            else Note(d,rightFoot,cross+new Point2(deck+450,-170),"KHÔNG GỜ: ĐẾ ĐẶT TRÊN MẶT HOÀN THIỆN\nLAN CAN CÓ THANH CHẮN THẤP; NEO XUYÊN LỚP HOÀN THIỆN VÀO BTCT");

            double planTop=cross.Y-p.TotalFloorThickness-crossRise-600;
            Point2 start = new Point2(900, planTop - SampleRun), end = start + new Point2(0, SampleRun);
            var left=new[]{start-new Point2(deck,0),end-new Point2(deck,0)};
            var right=new[]{start+new Point2(deck,0),end+new Point2(deck,0)};
            var part=new RampPart(new[]{start,end},true,left,right,left,right);
            d.Polylines.Add(new PolylinePrimitive(part.Boundary,true,StairLayers.PlanVisible));
            if(p.HasKerb)
            {
                RampFloorAssembly.Box(d,start-new Point2(deck,0),end-new Point2(half,0),StairLayers.RampKerb);
                RampFloorAssembly.Box(d,start+new Point2(half,0),end+new Point2(deck,0),StairLayers.RampKerb);
            }
            RampPlanMarkings.AddGrooves(d,part,p.HasKerb?(double?)p.ClearWidth:null);
            StairPlanGeometry.AddDirectionPath(d,new[]{start,end},p.ClearWidth);
            double grooveHalf = p.HasKerb ? half : deck;
            HorizontalChain(d, start.Y - DimOffset, new[] { start - new Point2(grooveHalf, 0), start + new Point2(grooveHalf, 0) });
            if (p.HasKerb)
                HorizontalChain(d, start.Y - 2 * DimOffset, new[] { left[0], right[0] });
            Dim(d, left[0], left[1], new Point2(left[0].X - 2 * DimOffset, start.Y), Math.PI * .5);
            AddGroovePitchDimension(d, start.X - grooveHalf, left[0].X - DimOffset);
            Title(d,new Point2(900,planTop+240),"MẶT BẰNG TRÍCH ĐOẠN BỀ MẶT CHỐNG TRƯỢT / MŨI TÊN ĐI LÊN");
            Note(d,start+new Point2(p.ClearWidth*.3,600),new Point2(Math.Max(2300, right[0].X + 450),planTop-450),
                "KÝ HIỆU RÃNH CHỮ V, BƯỚC NÉT 150\nQUY CÁCH RỘNG / SÂU RÃNH THEO VẬT LIỆU HOÀN THIỆN");
            Label(d,new Point2(900,start.Y-310),"QCVN 10:2024/BXD · BỀ MẶT CỨNG, KHÔNG GỒ GHỀ, KHÔNG TRƠN TRƯỢT",24);
            Label(d,new Point2(900,start.Y-420),"CẤU TẠO LỚP LÀ MẪU THIẾT KẾ; CỐT THÉP, NEO VÀ XỬ LÝ NƯỚC THEO HỒ SƠ CÔNG TRÌNH",22);
            return d;
        }

        private static void HorizontalChain(DrawingModel drawing, double y, IReadOnlyList<Point2> stations)
        {
            for (int i = 1; i < stations.Count; i++)
                Dim(drawing, stations[i - 1], stations[i], new Point2(stations[i].X, y), 0);
        }

        private static void AddGroovePitchDimension(DrawingModel drawing, double edgeX, double dimX)
        {
            var stations = drawing.Polylines.Where(polyline => polyline.LayerName == StairLayers.RampGrooves)
                .SelectMany(polyline => polyline.Vertices)
                .Where(point => Math.Abs(point.X - edgeX) < 1e-6)
                .OrderBy(point => point.Y)
                .ToArray();
            for (int i = 1; i < stations.Length; i++)
            {
                if (Math.Abs(stations[i].Y - stations[i - 1].Y - RampParameters.GrooveMarkPitch) > 1e-6) continue;
                Dim(drawing, stations[i - 1], stations[i], new Point2(dimX, 0), Math.PI * .5);
                break;
            }
        }
        private static string F(double value)=>value.ToString("0.##",CultureInfo.InvariantCulture);
        private static void Title(DrawingModel d,Point2 p,string text)=>Label(d,p,text,30);
        private static void Label(DrawingModel d,Point2 p,string text,double height)
            =>d.Texts.Add(new TextPrimitive(p,text,height,0,StairLayers.PlanText,TextAnchor.MiddleCenter));
        private static void Note(DrawingModel d,Point2 target,Point2 text,string value)
            =>d.Leaders.Add(new LeaderPrimitive(target,text-new Point2(80,0),text,value,24));
        private static void Dim(DrawingModel d,Point2 a,Point2 b,Point2 at,double rotation)
            =>d.Dimensions.Add(new DimensionPrimitive(a,b,at,rotation,5));
        private static void Vertical(DrawingModel d,Point2 a,double height,double x)
            =>Dim(d,a,a+new Point2(0,height),new Point2(x,a.Y),Math.PI*.5);
        private static void MemberBox(DrawingModel d,Point2 a,Point2 b,RailingMemberType type)
            =>d.Polylines.Add(new PolylinePrimitive(new[]{a,new Point2(b.X,a.Y),b,new Point2(a.X,b.Y)},true,StairLayers.Railing,
                drawOnTop:true,railingMember:type));
    }
}
