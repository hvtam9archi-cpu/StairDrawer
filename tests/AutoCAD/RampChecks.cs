using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

public sealed class NativeRampChecks
{
    private static Assembly Plugin;
    [CommandMethod("RAMPNATIVECHECK", CommandFlags.Modal)]
    public void Run()
    {
        Document document = Application.DocumentManager.MdiActiveDocument;
        string report = Environment.GetEnvironmentVariable("RAMP_CHECK_REPORT");
        try
        {
            Plugin = Assembly.LoadFrom(Environment.GetEnvironmentVariable("STAIR_SHEET_PLUGIN_PATH"));
            foreach (string command in new[] { "RAMPDRAW", "RAILDRAW" })
                Need(Plugin.GetTypes().SelectMany(t => t.GetMethods()).Any(m => m.GetCustomAttributes(typeof(CommandMethodAttribute), false)
                    .Cast<CommandMethodAttribute>().Any(a => a.GlobalName == command)), command + " not registered");
            foreach (string shape in new[] { "Straight", "LShape", "UShape", "UserPath" })
            foreach (int mode in new[] { 0, 1, 2, 3 })
            foreach (bool hasKerb in new[] { true, false })
            foreach (bool stone in new[] { false, true }) Check(document.Database, shape, mode, hasKerb, stone);
            foreach (string shape in new[] { "Straight", "LShape", "UShape" })
            foreach (bool reverse in new[] { false, true })
            foreach (bool glass in new[] { false, true }) CheckStairMembers(document.Database, shape, reverse, glass);
            CheckRollback(document.Database);
            int railingCases = RailingRouteChecks.Run(Plugin, document.Database);
            string message = "PASS: 64 ramp views + 12 stair drawings + " + railingCases
                + " route railings; native DIM/hatches/leaders, exact arcs, zero-width members, placement and rollback.";
            if (!string.IsNullOrWhiteSpace(report)) File.WriteAllText(report, message);
            document.Editor.WriteMessage("\n" + message + "\n");
        }
        catch (System.Exception error)
        {
            System.Diagnostics.Trace.TraceError("RAMPNATIVECHECK failed: {0}", error);
            if (!string.IsNullOrWhiteSpace(report)) File.WriteAllText(report, "FAIL: " + error);
            document.Editor.WriteMessage("\nFAIL: RAMPNATIVECHECK: {0}\n", error);
        }
    }
    private static void Check(Database database, string shape, int mode, bool hasKerb, bool stone)
    {
        bool plan = mode == 0, detail = mode == 2, floor = mode == 3;
        int before = Count(database);
        using (Transaction fixture = database.TransactionManager.StartTransaction())
        {
            var space = (BlockTableRecord)fixture.GetObject(database.CurrentSpaceId, OpenMode.ForRead);
            var existing = new System.Collections.Generic.HashSet<ObjectId>(space.Cast<ObjectId>());
            object layout = Layout(shape, hasKerb, stone);
            object drawing = floor ? Type("Geometry.RampFloorDetailGeometry").GetMethod("Create").Invoke(null, new[] { layout.GetType().GetProperty("Parameters").GetValue(layout) }) : detail
                ? Type("Geometry.RampDetailGeometry").GetMethod("Create").Invoke(null, new[] { layout.GetType().GetProperty("Parameters").GetValue(layout) })
                : Type("Geometry.RampGeometry").GetMethod(plan ? "CreatePlan" : "CreateSection").Invoke(null, new[] { layout });
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"),
                new Point3d(1250, 2500, 125), new Vector3d(Math.Cos(.37), Math.Sin(.37), 0));
            object service = Activator.CreateInstance(Type("Services.StairDrawingService"));
            int count = (int)service.GetType().GetMethod("Draw").Invoke(service, new[] { database, drawing, placement });
            Entity[] entities = space.Cast<ObjectId>().Where(id => !existing.Contains(id))
                .Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Entity>().ToArray();
            Need(entities.Length == count && count > 10, "Incorrect ramp entity count");
            RotatedDimension[] dimensions = entities.OfType<RotatedDimension>().ToArray();
            object[] expected = ((IEnumerable)drawing.GetType().GetProperty("Dimensions").GetValue(drawing)).Cast<object>().ToArray();
            Need(dimensions.Length == expected.Length, "Selected drawing contains incorrect number of dimensions");
            for (int i = 0; i < dimensions.Length; i++)
            {
                Need(Math.Abs(dimensions[i].Measurement - (double)expected[i].GetType().GetProperty("Measurement").GetValue(expected[i])) < .001,
                    "Ramp DIM differs from selected model: " + shape + "/" + plan);
                object linePoint = expected[i].GetType().GetProperty("LinePoint").GetValue(expected[i]);
                double x = (double)linePoint.GetType().GetProperty("X").GetValue(linePoint);
                double y = (double)linePoint.GetType().GetProperty("Y").GetValue(linePoint);
                var target = new Point3d(1250 + x * Math.Cos(.37) - y * Math.Sin(.37),
                    2500 + x * Math.Sin(.37) + y * Math.Cos(.37), 125);
                var axis = new Vector3d(Math.Cos(dimensions[i].Rotation), Math.Sin(dimensions[i].Rotation), 0);
                Vector3d displacement = dimensions[i].DimLinePoint - target;
                double rowOffset = displacement.X * axis.Y - displacement.Y * axis.X;
                Need(Math.Abs(rowOffset) < .001, "Native DIM moved off the drawing's planned row or column: "
                    + shape + "/" + mode + " #" + i + ", offset " + rowOffset);
                string prefix = (string)expected[i].GetType().GetProperty("TextPrefix").GetValue(expected[i]);
                if (prefix.Length > 0) Need(dimensions[i].DimensionText == prefix + "<>", "Native DIM lost its diameter or radius symbol");
            }
            Need(dimensions.All(d => Math.Abs(d.Dimlfac - 1) < 1e-9), "DIM measurement scale changed");
            Need(entities.OfType<Hatch>().Any(h => h.PatternName == "M_BTCT" && h.Associative) == !plan, "Unselected view leaked into drawing");
            Need(entities.OfType<Polyline>().Any(poly => poly.Layer == "RAMP-KERB" || poly.Layer == "RAMP-KERB-CUT") == hasKerb,
                "Native kerb appears despite disabled option, or is absent when enabled");
            Need(entities.OfType<Polyline>().All(poly => Math.Abs(poly.Elevation - 125) < .001), "Insertion elevation lost");
            Need(database.TransactionManager.TopTransaction == fixture, "Ramp leaked a transaction");
            CheckMembers(drawing, entities);
            object[] expectedLeaders = ((IEnumerable)drawing.GetType().GetProperty("Leaders").GetValue(drawing)).Cast<object>().ToArray();
            Leader[] leaders = entities.OfType<Leader>().ToArray();
            Need(leaders.Length == expectedLeaders.Length && leaders.Length >= (plan ? 1 : 4), "Native material leaders are missing");
            for (int i = 0; i < leaders.Length; i++)
            {
                var note = fixture.GetObject(leaders[i].Annotation, OpenMode.ForRead) as MText;
                string text = (string)expectedLeaders[i].GetType().GetProperty("Text").GetValue(expectedLeaders[i]);
                Need(note != null && note.Contents == text.Replace("\n", "\\P") && leaders[i].HasArrowHead,
                    "Leader material text is missing, detached or changed");
                object target = expectedLeaders[i].GetType().GetProperty("Target").GetValue(expectedLeaders[i]);
                double tx = (double)target.GetType().GetProperty("X").GetValue(target);
                double ty = (double)target.GetType().GetProperty("Y").GetValue(target);
                Need(leaders[i].VertexAt(0).DistanceTo(new Point3d(1250 + tx * Math.Cos(.37) - ty * Math.Sin(.37),
                    2500 + tx * Math.Sin(.37) + ty * Math.Cos(.37), 125)) < .001, "Material leader misses its component after rotation");
                Need(Math.Abs(note.Rotation - .37) < 1e-7 && Math.Abs(note.Location.Z - 125) < .001,
                    "Material text does not follow placement rotation/elevation");
            }
            if (plan)
            {
                Polyline[] arrow = entities.OfType<Polyline>().Where(poly => poly.Layer == "ABC_A_Anotation").ToArray();
                Need(arrow.Length == 3 && arrow.Count(poly => Math.Abs(poly.ConstantWidth - 45) < .001) == 2
                    && arrow.All(poly => !poly.Closed), "Native direction arrow differs from Codex/New stair style");
                Need(entities.OfType<DBText>().Any(t => t.TextString == "RAM DỐC i=8.33%"), "Native ramp percentage label missing");
                Polyline[] grooves = entities.OfType<Polyline>().Where(poly => poly.Layer == "RAMP-GROOVES").ToArray();
                Need(grooves.Length > 0 && grooves.All(poly => !poly.Closed && (poly.NumberOfVertices == 2 || poly.NumberOfVertices == 3) && poly.ConstantWidth == 0),
                    "Native V-shaped groove marks are missing or use Width");
                Need(!entities.OfType<Line>().Any(line => line.Layer == "ABC_A_NetThay"), "The old X symbol remains in the native plan");
            }
            if (!plan) Need(entities.OfType<Wipeout>().Count() == (detail ? 3 : floor ? 0 : 2), "Missing handrail masks in DWG");
            if (!plan) Need(entities.OfType<Hatch>().Any(h=>h.Layer=="RAMP-SLOPE-FILL" && h.Associative),
                "Variable-depth slope fill hatch missing");
            if (floor || mode==1)
            {
                Func<Point2d,double> localY=point=>-(point.X-1250)*Math.Sin(.37)+(point.Y-2500)*Math.Cos(.37);
                var slabs=entities.OfType<Polyline>().Where(poly=>poly.Layer=="STAIR-CONCRETE").ToArray();
                Need(slabs.Length==(floor?2:1),"Supporting floor slab sections are missing");
                foreach(var slab in slabs)
                {
                    double[] y=Enumerable.Range(0,slab.NumberOfVertices).Select(i=>localY(slab.GetPoint2dAt(i))).ToArray();
                    Need(slab.Closed && y.Length==4 && Math.Abs(y.Max()-y.Min()-150)<.001
                        && y.All(v=>Math.Abs(v-y.Min())<.001 || Math.Abs(v-y.Max())<.001),
                        "Native supporting slab is not horizontal after placement rotation");
                }
                Need(dimensions.Any(d=>Math.Abs(d.Measurement-150)<.001 && Math.Abs(d.Rotation-(.37+Math.PI*.5))<1e-7),
                    "Horizontal base slab thickness DIM is not vertical");
            }
            if (floor)
            {
                Need(entities.OfType<Hatch>().Any(h => h.Layer == "RAMP-FLOOR-MORTAR" && h.Associative), "Mortar hatch missing from floor construction detail");
                Need(entities.OfType<Hatch>().Any(h => h.Layer == "RAMP-FLOOR-STONE" && h.Associative) == stone, "Wrong floor finish hatch");
                Need(dimensions.Any(d => Math.Abs(d.Measurement-20)<.001
                    && Math.Abs(d.Rotation-(.37+Math.PI*.5+Math.Atan(1.0/12)))<1e-7), "Floor layer DIM is not normal to the incline");
            }
            if (mode == 1)
            {
                Polyline[] metal = entities.OfType<Polyline>().Where(poly => poly.Layer == "STAIR-RAILING").ToArray();
                Need(metal.All(poly => Math.Abs(poly.ConstantWidth) < 1e-9), "Section metal remains thick centerlines");
                Func<Point2d, double> localX = point => (point.X - 1250) * Math.Cos(.37) + (point.Y - 2500) * Math.Sin(.37);
                double[] posts = metal.Where(poly => poly.Closed && poly.NumberOfVertices >= 4).Select(poly =>
                    Enumerable.Range(0, poly.NumberOfVertices).Select(i => localX(poly.GetPoint2dAt(i))).ToArray())
                    .Where(x => Math.Abs(x.Max() - x.Min() - 50) < .001).Select(x => (x.Min() + x.Max()) * .5).OrderBy(x => x).ToArray();
                Need(posts.Length > 2 && Enumerable.Range(1, posts.Length - 1).All(i => posts[i] - posts[i - 1] <= 1200.001),
                    "Native 50 mm round posts are missing or spaced too far apart");
            }
        }
        Need(Count(database) == before, "Fixture rollback left ramp entities");
    }

    private static void CheckMembers(object model, Entity[] entities)
    {
        var actual = entities.OfType<Polyline>().Where(poly => poly.Layer == "STAIR-RAILING").ToList();
        var expected = ((IEnumerable)model.GetType().GetProperty("Polylines").GetValue(model)).Cast<object>()
            .Where(poly => (string)poly.GetType().GetProperty("LayerName").GetValue(poly) == "STAIR-RAILING").ToArray();
        Need(actual.Count == expected.Length, "Railing components were merged, split, or dropped during DWG output");
        foreach (object member in expected)
        {
            Point2d[] points = ((IEnumerable)member.GetType().GetProperty("Vertices").GetValue(member)).Cast<object>()
                .Select(p => new Point2d((double)p.GetType().GetProperty("X").GetValue(p), (double)p.GetType().GetProperty("Y").GetValue(p)))
                .Select(p => new Point2d(1250 + p.X * Math.Cos(.37) - p.Y * Math.Sin(.37), 2500 + p.X * Math.Sin(.37) + p.Y * Math.Cos(.37))).ToArray();
            Polyline found = actual.FirstOrDefault(poly => poly.Closed && poly.NumberOfVertices == points.Length
                && Enumerable.Range(0, points.Length).All(i => poly.GetPoint2dAt(i).GetDistanceTo(points[i]) < .001));
            Need(found != null, "A physical railing member is no longer one complete native polyline");
            double[] bulges = ((IEnumerable)member.GetType().GetProperty("Bulges").GetValue(member)).Cast<double>().ToArray();
            Need(Enumerable.Range(0, bulges.Length).All(i => Math.Abs(found.GetBulgeAt(i) - bulges[i]) < 1e-9),
                "Circular post/base or bent handrail lost its exact native arcs");
            Need(Math.Abs(found.ConstantWidth) < 1e-9 && Enumerable.Range(0, found.NumberOfVertices)
                .All(i => found.GetStartWidthAt(i) == 0 && found.GetEndWidthAt(i) == 0), "Railing polyline has a nonzero global or segment Width");
            actual.Remove(found);
        }
    }
    private static object StairModel(string shape, bool reverse, bool glass)
    {
        object parameters = Activator.CreateInstance(Type("Models.StairSectionParameters"), new[] {
            Enum.Parse(Type("Models.StairPlanType"), shape), 3600.0, (object)20, shape == "Straight" ? 20 : 10,
            250.0, 1000.0, 120.0, 20.0, true, Enum.Parse(Type("Models.StairRailingType"), glass ? "Glass" : "Iron"), 900.0,
            Activator.CreateInstance(Type("Models.UTurnSteps")), 1000.0, 1400.0, false, 100.0,
            Activator.CreateInstance(Type("Models.StairCutSelection"), new object[] { .5, reverse }) });
        return Type("Geometry.StairSectionGeometry").GetMethod("Create").Invoke(null, new[] { parameters });
    }
    private static void CheckStairMembers(Database database, string shape, bool reverse, bool glass)
    {
        int before = Count(database);
        using (Transaction fixture = database.TransactionManager.StartTransaction())
        {
            var space = (BlockTableRecord)fixture.GetObject(database.CurrentSpaceId, OpenMode.ForRead);
            var existing = new System.Collections.Generic.HashSet<ObjectId>(space.Cast<ObjectId>());
            object model = StairModel(shape, reverse, glass);
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"), new Point3d(1250, 2500, 125),
                new Vector3d(Math.Cos(.37), Math.Sin(.37), 0));
            object service = Activator.CreateInstance(Type("Services.StairDrawingService"));
            service.GetType().GetMethod("Draw").Invoke(service, new[] { database, model, placement });
            CheckMembers(model, space.Cast<ObjectId>().Where(id => !existing.Contains(id))
                .Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Entity>().ToArray());
        }
        Need(Count(database) == before, "Stair member fixture did not roll back");
    }
    [CommandMethod("RAMPEXAMPLE", CommandFlags.Modal)]
    public void Example()
    {
        Plugin = Assembly.LoadFrom(Environment.GetEnvironmentVariable("STAIR_SHEET_PLUGIN_PATH"));
        Database database = Application.DocumentManager.MdiActiveDocument.Database;
        object service = Activator.CreateInstance(Type("Services.StairDrawingService"));
        string[] shapes = { "Straight", "LShape", "UShape", "Straight", "Straight" };
        Point3d[] origins = { Point3d.Origin, new Point3d(0, -14000, 0), new Point3d(20000, -8000, 0),
            new Point3d(0, -18000, 0), new Point3d(28000, 0, 0) };
        foreach (bool hasKerb in new[] { true, false })
        for (int i = 0; i < shapes.Length; i++)
        {
            object layout = Layout(shapes[i], hasKerb);
            object model = i == 4
                ? Type("Geometry.RampDetailGeometry").GetMethod("Create").Invoke(null, new[] { layout.GetType().GetProperty("Parameters").GetValue(layout) })
                : Type("Geometry.RampGeometry").GetMethod(i == 3 ? "CreateSection" : "CreatePlan").Invoke(null, new[] { layout });
            Point3d at = origins[i] + new Vector3d(0, hasKerb ? 0 : -36000, 0);
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"), at, Vector3d.XAxis);
            service.GetType().GetMethod("Draw").Invoke(service, new[] { database, model, placement });
            using (Transaction tx = database.TransactionManager.StartTransaction())
            {
                var space = (BlockTableRecord)tx.GetObject(database.CurrentSpaceId, OpenMode.ForWrite);
                var caption = new DBText { Position = at + new Vector3d(0, 2500, 0), Height = 220,
                    TextString = hasKerb ? "CO GO 150x100 / TRU TREN GO" : "KHONG GO / TRU TREN MAT DOC", Layer = "ABC_A_Text" };
                space.AppendEntity(caption); tx.AddNewlyCreatedDBObject(caption, true); tx.Commit();
            }
        }
        foreach (bool hasKerb in new[] { true, false })
        foreach (bool stone in new[] { false, true })
        {
            object layout = Layout("Straight", hasKerb, stone);
            object parameters = layout.GetType().GetProperty("Parameters").GetValue(layout);
            object model = Type("Geometry.RampFloorDetailGeometry").GetMethod("Create").Invoke(null, new[] { parameters });
            Point3d at = new Point3d(stone ? 52000 : 45000, hasKerb ? 0 : -12000, 0);
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"), at, Vector3d.XAxis);
            service.GetType().GetMethod("Draw").Invoke(service, new[] { database, model, placement });
        }
        object stairPlacement = Activator.CreateInstance(Type("Interaction.StairPlacement"), new Point3d(15000, -18000, 0), Vector3d.XAxis);
        service.GetType().GetMethod("Draw").Invoke(service, new[] { database, StairModel("Straight", false, false), stairPlacement });
        RailingRouteChecks.AddExamples(Plugin, database);
        database.SaveAs(Environment.GetEnvironmentVariable("RAMP_SAMPLE_DWG"), DwgVersion.Current);
    }
    private static void CheckRollback(Database database)
    {
        int before = Count(database);
        object layout = Layout("LShape");
        object plan = Type("Geometry.RampGeometry").GetMethod("CreatePlan").Invoke(null, new[] { layout });
        object service = Activator.CreateInstance(Type("Services.StairDrawingService"));
        object batch = Batch(new[] { plan, plan }, new[] { Point3d.Origin, Point3d.Origin }, true);
        bool rejected = false;
        try { service.GetType().GetMethod("DrawBatch").Invoke(service, new[] { database, batch }); }
        catch (TargetInvocationException error) when (error.InnerException is ArgumentException) { rejected = true; }
        Need(rejected && Count(database) == before, "Batch failure did not roll back all drawings");
    }
    private static object Layout(string shape, bool hasKerb = true, bool stone = false)
    {
        object parameters = Activator.CreateInstance(Type("Models.RampParameters"), new[] {
            Enum.Parse(Type("Models.RampLayoutType"), shape), 600.0, 12.0, 1500.0, 1500.0, 200.0, 150.0, (object)true, hasKerb,
            Enum.Parse(Type("Models.RampFloorFinish"),stone?"RoughStone":"TexturedMortar") });
        Array path = null;
        if (shape == "UserPath")
        {
            Type pointType = Type("Models.Point2");
            path = Array.CreateInstance(pointType, 3);
            path.SetValue(Activator.CreateInstance(pointType, new object[] { 1200000.0, -3400000.0 }), 0);
            path.SetValue(Activator.CreateInstance(pointType, new object[] { 1209000.0, -3400000.0 }), 1);
            path.SetValue(Activator.CreateInstance(pointType, new object[] { 1209000.0, -3391000.0 }), 2);
        }
        return Type("Geometry.RampGeometry").GetMethod("CreateLayout").Invoke(null, new[] { parameters, path });
    }
    private static object Batch(object[] models, Point3d[] origins, bool invalidLast)
    {
        Type pairType = Type("Services.StairDrawingPlacement");
        IList batch = (IList)Activator.CreateInstance(typeof(System.Collections.Generic.List<>).MakeGenericType(pairType));
        for (int i = 0; i < models.Length; i++)
        {
            Vector3d direction = invalidLast && i == models.Length - 1 ? new Vector3d(0, 0, 0) : new Vector3d(Math.Cos(.37), Math.Sin(.37), 0);
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"), origins[i], direction);
            batch.Add(Activator.CreateInstance(pairType, models[i], placement));
        }
        return batch;
    }
    private static int Count(Database database)
    {
        using (Transaction transaction = database.TransactionManager.StartOpenCloseTransaction())
            return ((BlockTableRecord)transaction.GetObject(database.CurrentSpaceId, OpenMode.ForRead)).Cast<ObjectId>().Count();
    }
    private static Type Type(string name) => Plugin.GetType("StairDrawer." + name, true);
    private static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
