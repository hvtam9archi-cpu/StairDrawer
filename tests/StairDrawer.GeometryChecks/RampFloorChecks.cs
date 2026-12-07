using System;
using System.Linq;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class RampFloorChecks
{
    public static void Run()
    {
        int count=0;
        double factor=Math.Sqrt(1+1.0/144), normalAngle=Math.PI*.5+Math.Atan(1.0/12);
        foreach (RampFloorFinish finish in Enum.GetValues(typeof(RampFloorFinish)))
        foreach (bool kerb in new[]{true,false})
        foreach (double slab in new[]{80.0,150,500})
        {
            var p=new RampParameters(RampLayoutType.Straight,slabThickness:slab,hasKerb:kerb,floorFinish:finish);
            Need(p.WithRise(1200).FloorFinish==finish, "Route rise update loses the floor finish");
            DrawingModel detail=RampFloorDetailGeometry.Create(p);
            Need(detail.Texts.Any(t=>t.Text.Contains("C–C")) && detail.Texts.Any(t=>t.Text.Contains("D–D")),"Floor detail views missing");
            var rows=detail.Polylines.Where(poly=>(poly.LayerName==StairLayers.RampMortar
                || poly.LayerName==StairLayers.RampStone) && poly.Vertices.Max(v=>v.Y)>0).ToArray();
            Need(rows.Length==(finish==RampFloorFinish.RoughStone?2:1),"Wrong number of finish layers in C-C");
            foreach(var row in rows)
            {
                RampRailingOrthographic.Slice(row,900,out double low,out double high);
                double thickness=(high-low)/factor;
                Need(Math.Abs(thickness-20)<.001,
                    "Floor layer thickness is not measured normal to the incline");
            }
            var dims=detail.Dimensions.Where(dim=>Math.Abs(dim.Rotation-normalAngle)<1e-7).ToArray();
            Need(dims.Length==rows.Length && dims.All(dim=>Math.Abs(dim.Measurement-20)<.001),
                "Finish thickness dimensions do not match the slope layers");
            Need(detail.Dimensions.Count(dim=>Math.Abs(dim.Rotation-Math.PI*.5)<1e-7 && Math.Abs(dim.Measurement-slab)<.001)>=2,
                "The horizontal base slab thickness is not dimensioned vertically in both sections");
            CheckDrawingDimensions(detail, p);
            var baseSlabs=detail.Polylines.Where(poly=>poly.LayerName==StairLayers.Concrete).ToArray();
            Need(baseSlabs.Length==2,"Floor detail does not contain both supporting slab sections");
            foreach(var baseSlab in baseSlabs) CheckFlatSlab(baseSlab,slab);
            var cBase=baseSlabs.Single(poly=>poly.Vertices.Max(v=>v.Y)>-1000);
            var cFill=detail.Polylines.Single(poly=>poly.LayerName==StairLayers.RampSlopeFill && poly.Vertices.Max(v=>v.Y)>-1000);
            double baseY=cBase.Vertices.Max(v=>v.Y);
            Need(Math.Abs(baseY+p.FinishBuildUp)<.001,"The base plane is not below the lower landing finish");
            foreach(double station in new[]{600.0,900,1200,1650})
            {
                Need(RampRailingOrthographic.Slice(cFill,station,out double low,out double high),"Slope fill missing at raised station");
                Need(Math.Abs(low-baseY)<.001,"Slope fill floats above, or penetrates, the horizontal slab");
                double walking=station>1500?100:(station-300)/12;
                double finishDepth=station>1500?p.FinishBuildUp:p.FinishBuildUp*factor;
                Need(Math.Abs(high-(walking-finishDepth))<.001,"Slope fill does not meet the underside of the finish");
            }
            var dBase=baseSlabs.Single(poly=>poly.Vertices.Max(v=>v.Y)<-1000);
            var dFill=detail.Polylines.Single(poly=>poly.LayerName==StairLayers.RampSlopeFill && poly.Vertices.Max(v=>v.Y)<-1000);
            Need(Math.Abs(dBase.Vertices.Max(v=>v.Y)+1400+100+p.FinishBuildUp)<.001
                && Math.Abs(dFill.Vertices.Min(v=>v.Y)-dBase.Vertices.Max(v=>v.Y))<.001,
                "Upper-landing transverse section does not share the longitudinal base datum");
            Need(detail.Polylines.Any(poly=>poly.LayerName==StairLayers.RampStone)==(finish==RampFloorFinish.RoughStone),"Wrong floor finish shown");
            var kerbs=detail.Polylines.Where(poly=>poly.LayerName==StairLayers.RampKerbCut).ToArray();
            Need(kerbs.Length==(kerb?2:0),"Floor-edge detail ignores kerb selection");
            foreach(var edge in kerbs)
                Need(Math.Abs(edge.Vertices.Min(v=>v.Y)+1400+p.FinishBuildUp)<.001,
                    "Kerb does not connect through the finish layers to the concrete slab");
            foreach(var member in detail.Polylines.Where(poly=>poly.RailingMember==RailingMemberType.Post || poly.RailingMember==RailingMemberType.BasePlate))
                Need(Math.Abs(member.Vertices.Min(v=>v.Y)+1400-p.SupportHeight)<.001 && member.Closed && member.GlobalWidth==0,
                    "Floor-edge post/base seating differs from the railing assembly");
            RampLayout layout=RampGeometry.CreateLayout(p);
            DrawingModel main=RampGeometry.CreateSection(layout);
            var concrete=main.Polylines.Single(poly=>poly.LayerName==StairLayers.Concrete);
            CheckFlatSlab(concrete,slab);
            RampRailingOrthographic.Slice(concrete,600,out double concreteLow,out double concreteHigh);
            Need(Math.Abs(concreteHigh+p.FinishBuildUp)<.001 && Math.Abs(concreteLow+p.TotalFloorThickness)<.001,
                "Main ramp section does not share the floor-detail construction layers");
            RampRailingOrthographic.Slice(concrete,concrete.Vertices.Max(v=>v.X)-100,out double farLow,out double farHigh);
            Need(Math.Abs(farLow-concreteLow)<.001 && Math.Abs(farHigh-concreteHigh)<.001,
                "The upper end of the base slab slopes with the ramp");
            var surface=main.Polylines.Single(poly=>poly.LayerName==StairLayers.Finish);
            Need(Math.Abs(surface.Vertices.First().Y)<.001 && Math.Abs(surface.Vertices.Last().Y-p.Rise)<.001,
                "Floor finish changes the walking datum or total ramp rise");
            Need(detail.Polylines.Where(poly=>poly.Closed).All(poly=>Math.Abs(Enumerable.Range(0,poly.Vertices.Count).Sum(i=>
                poly.Vertices[i].X*poly.Vertices[(i+1)%poly.Vertices.Count].Y-poly.Vertices[(i+1)%poly.Vertices.Count].X*poly.Vertices[i].Y))>1),
                "Floor detail has a degenerate material/member polygon");
            Need(detail.Leaders.Any(l=>l.Text.Contains("BTCT")) && detail.Leaders.Any(l=>l.Text.Contains("HOÀN THIỆN")),"Construction material leaders missing");
            DrawingModel comparison=RampDetailGeometry.CreateProjectionComparison(p);
            var postCut=comparison.Polylines.Single(poly=>poly.LayerName==StairLayers.Concrete
                && poly.Vertices.Min(v=>v.X)>3000 && poly.Vertices.Max(v=>v.X)<4000);
            var bayCut=comparison.Polylines.Single(poly=>poly.LayerName==StairLayers.Concrete && poly.Vertices.Min(v=>v.X)>4000);
            CheckFlatSlab(postCut,slab); CheckFlatSlab(bayCut,slab);
            Need(Math.Abs(postCut.Vertices.Max(v=>v.Y)-bayCut.Vertices.Max(v=>v.Y)-50)<.001,
                "Railing A-A/B-B base sections do not account for the 50mm rise between cutting stations");
            count++;
        }
        foreach(RampLayoutType shape in Enum.GetValues(typeof(RampLayoutType)))
        foreach(bool kerb in new[]{true,false})
        {
            var p=new RampParameters(shape,rise:1800,hasKerb:kerb);
            var path=shape==RampLayoutType.UserPath?new[]{new Point2(0,0),new Point2(18000,0),new Point2(18000,18000)}:null;
            DrawingModel main=RampGeometry.CreateSection(RampGeometry.CreateLayout(p,path));
            var slab=main.Polylines.Single(poly=>poly.LayerName==StairLayers.Concrete);
            var fill=main.Polylines.Single(poly=>poly.LayerName==StairLayers.RampSlopeFill);
            CheckFlatSlab(slab,p.SlabThickness);
            double y=slab.Vertices.Max(v=>v.Y), end=slab.Vertices.Max(v=>v.X);
            foreach(double station in new[]{end*.4,end*.7,end-100})
            {
                Need(RampRailingOrthographic.Slice(fill,station,out double bottom,out double top) && top>bottom,
                    "Variable-depth fill is missing beneath the raised ramp/landing");
                Need(Math.Abs(bottom-y)<.001,"Base is stepped or sloped under a multi-flight ramp");
            }
        }
        Console.WriteLine("PASS: "+count+" floor assemblies + 8 multi-flight routes; horizontal 80-500mm base slabs, variable-depth fill, normal finish layers and matching upper-landing/railing sections.");
    }
    private static void CheckFlatSlab(PolylinePrimitive slab,double thickness)
    {
        double low=slab.Vertices.Min(v=>v.Y),high=slab.Vertices.Max(v=>v.Y);
        Need(slab.Closed && slab.Vertices.Count==4 && Math.Abs(high-low-thickness)<.001
            && slab.Vertices.All(v=>Math.Abs(v.Y-low)<.001 || Math.Abs(v.Y-high)<.001),
            "Supporting slab is not a constant-thickness horizontal rectangle");
    }
    private static void CheckDrawingDimensions(DrawingModel drawing, RampParameters parameters)
    {
        var horizontal = drawing.Dimensions.Where(dim => Math.Abs(dim.Rotation) < 1e-7).ToArray();
        var riseChain = horizontal.Where(dim => dim.Start.Y > -800 && dim.Measurement < 1800).OrderBy(dim => dim.Start.X).ToArray();
        CheckChain(riseChain, new[] { 300.0, 1200, 300 }, horizontal, 1800, "C–C length");
        double fullWidth = parameters.ClearWidth + 2 * parameters.SideMargin;
        var widthChain = horizontal.Where(dim => dim.Start.Y < -800 && dim.Start.Y > -1400 && dim.Measurement < fullWidth)
            .OrderBy(dim => dim.Start.X).ToArray();
        CheckChain(widthChain, new[] { parameters.SideMargin, parameters.ClearWidth, parameters.SideMargin },
            horizontal, fullWidth, "D–D width");

        var vertical = drawing.Dimensions.Where(dim => Math.Abs(dim.Rotation - Math.PI * .5) < 1e-7).ToArray();
        var layers = vertical.Where(dim => dim.Start.Y <= -1400 && dim.Start.Y > -2100
            && Math.Abs(dim.Start.X - (900 - fullWidth * .5 - 105)) < .001)
            .OrderBy(dim => dim.Start.Y).ToArray();
        double[] layerThicknesses = { parameters.SlabThickness, 100, parameters.FinishBuildUp };
        Need(layers.Length == layerThicknesses.Length, "D–D layer thicknesses do not share one dimension column");
        for (int i = 0; i < layers.Length; i++)
        {
            Need(Math.Abs(layers[i].Measurement - layerThicknesses[i]) < .001
                && (i == 0 || (layers[i].Start - layers[i - 1].End).Length < .001),
                "D–D thickness dimensions are incomplete or do not share datum points");
        }
        Need(vertical.Any(dim => Math.Abs(dim.Measurement - (parameters.TotalFloorThickness + 100)) < .001 && dim.Start.Y <= -1400),
            "D–D total depth is missing");
        Need(vertical.Any(dim => Math.Abs(dim.Measurement - 100) < .001 && Math.Abs(dim.Start.Y) < .001),
            "C–C rise is missing");
        Need(vertical.Any(dim => Math.Abs(dim.Measurement - 1200) < .001 && dim.Start.Y < -2100),
            "Plan extract length is missing");
        var planWidths = horizontal.Where(dim => dim.Start.Y < -2100).Select(dim => dim.Measurement).ToArray();
        Need(planWidths.Length == (parameters.HasKerb ? 2 : 1) && planWidths.Any(width => Math.Abs(width - fullWidth) < .001)
            && (!parameters.HasKerb || planWidths.Any(width => Math.Abs(width - parameters.ClearWidth) < .001)),
            "Plan extract must dimension its full width and finished strip when different");
        var groovePitch = vertical.Single(dim => Math.Abs(dim.Measurement - RampParameters.GrooveMarkPitch) < .001
            && dim.Start.Y < -2100);
        var grooveVertices = drawing.Polylines.Where(poly => poly.LayerName == StairLayers.RampGrooves)
            .SelectMany(poly => poly.Vertices).ToArray();
        Need(grooveVertices.Any(vertex => (vertex - groovePitch.First).Length < .001)
            && grooveVertices.Any(vertex => (vertex - groovePitch.Second).Length < .001),
            "Groove pitch dimension does not touch the drawn marks");
    }

    private static void CheckChain(DimensionPrimitive[] chain, double[] expected,
        DimensionPrimitive[] dimensions, double total, string name)
    {
        Need(chain.Length == expected.Length, name + " dimension chain is incomplete");
        for (int i = 0; i < chain.Length; i++)
        {
            Need(Math.Abs(chain[i].Measurement - expected[i]) < .001
                && (i == 0 || (chain[i].Start - chain[i - 1].End).Length < .001),
                name + " dimensions are incorrect or not collinear");
        }
        Need(dimensions.Any(dim => Math.Abs(dim.Measurement - total) < .001
            && Math.Abs(dim.Start.X - chain[0].Start.X) < .001 && Math.Abs(dim.End.X - chain.Last().End.X) < .001
            && Math.Abs(dim.Start.Y - chain[0].Start.Y) >= 100
            && Math.Abs(dim.Start.Y - chain[0].Start.Y) <= 150),
            name + " overall dimension is not aligned with the chain");
    }

    private static void Need(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
}
