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
            Need(Plugin.GetTypes().SelectMany(t => t.GetMethods()).Any(m => m.GetCustomAttributes(typeof(CommandMethodAttribute), false)
                .Cast<CommandMethodAttribute>().Any(a => a.GlobalName == "RAMPDRAW")), "RAMPDRAW not registered");
            foreach (string shape in new[] { "Straight", "LShape", "UShape", "UserPath" })
            foreach (bool plan in new[] { true, false }) Check(document.Database, shape, plan);
            CheckRollback(document.Database);
            string message = "PASS: 8 native single-view ramp drawings (straight/L/U/user path), real dimensions, associative concrete hatch, rotated WCS placement and rollback.";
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
    private static void Check(Database database, string shape, bool plan)
    {
        int before = Count(database);
        using (Transaction fixture = database.TransactionManager.StartTransaction())
        {
            var space = (BlockTableRecord)fixture.GetObject(database.CurrentSpaceId, OpenMode.ForRead);
            var existing = new System.Collections.Generic.HashSet<ObjectId>(space.Cast<ObjectId>());
            object layout = Layout(shape);
            object drawing = Type("Geometry.RampGeometry").GetMethod(plan ? "CreatePlan" : "CreateSection").Invoke(null, new[] { layout });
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
                Need(Math.Abs(dimensions[i].Measurement - (double)expected[i].GetType().GetProperty("Measurement").GetValue(expected[i])) < .001,
                    "Ramp DIM differs from selected model: " + shape + "/" + plan);
            Need(dimensions.All(d => Math.Abs(d.Dimlfac - 1) < 1e-9), "DIM measurement scale changed");
            Need(entities.OfType<Hatch>().Any(h => h.PatternName == "M_BTCT" && h.Associative) == !plan, "Unselected view leaked into drawing");
            Need(entities.OfType<Polyline>().All(poly => Math.Abs(poly.Elevation - 125) < .001), "Insertion elevation lost");
            Need(database.TransactionManager.TopTransaction == fixture, "Ramp leaked a transaction");
        }
        Need(Count(database) == before, "Fixture rollback left ramp entities");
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
    private static object Layout(string shape)
    {
        object parameters = Activator.CreateInstance(Type("Models.RampParameters"), new[] {
            Enum.Parse(Type("Models.RampLayoutType"), shape), 600.0, 12.0, 1500.0, 1500.0, 200.0, 150.0, (object)true });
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
