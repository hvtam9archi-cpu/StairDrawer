using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

public sealed class NativeSheetLayoutChecks
{
    private static Assembly Plugin;
    private const BindingFlags InstanceMethods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [CommandMethod("STAIRSHEETCHECK", CommandFlags.Modal)]
    public void Run()
    {
        Document document = Application.DocumentManager.MdiActiveDocument;
        try
        {
            string pluginPath = Environment.GetEnvironmentVariable("STAIR_SHEET_PLUGIN_PATH");
            if (string.IsNullOrWhiteSpace(pluginPath) || !File.Exists(pluginPath))
                throw new InvalidOperationException("Set STAIR_SHEET_PLUGIN_PATH to the built StairDrawer.dll.");
            Plugin = Assembly.LoadFrom(pluginPath);
            document.Editor.WriteMessage("\nTesting plugin: {0}", Plugin.Location);
            Database db = document.Database;
            double originalScale = db.Dimscale;
            try
            {
                CheckDirectDrawing(db);
                foreach (string shape in new[] { "Straight", "LShape", "UShape" })
                {
                    int first = Check(db, shape, 1, 0, 1, false, false);
                    int second = Check(db, shape, 200, 0, 1, false, false);
                    Need(first == second, "Selected A3 scale depends on the drawing DIMSCALE");
                }
                Check(db, "UShape", 1, .47, 1, false, false);
                Check(db, "UShape", 1, .31, .5, false, false);
                Check(db, "UShape", 1, 0, 1, true, true);
                Check(db, "UShape", 1, 0, 1, false, false, glass: true);
                Check(db, "UShape", 1, .47, 2, false, false, true);
                document.Editor.WriteMessage("\nPASS: native A3 layout, text, Callout dimensions, trial rollback and DIMSCALE independence.\n");
            }
            finally { db.Dimscale = originalScale; }
        }
        catch (System.Exception error)
        {
            System.Diagnostics.Trace.TraceError("STAIRSHEETCHECK failed: {0}", error);
            document.Editor.WriteMessage("\nFAIL: STAIRSHEETCHECK: {0}\n", error);
        }
    }

    private static void CheckDirectDrawing(Database db)
    {
        using (Transaction fixture = db.TransactionManager.StartTransaction())
        {
            Type parametersType = Type("Models.StairSectionParameters");
            ConstructorInfo constructor = parametersType.GetConstructors().Single();
            var values = new Dictionary<string, object>
            {
                ["planType"] = Enum.Parse(Type("Models.StairPlanType"), "Straight"),
                ["floorHeight"] = 3600.0, ["totalRisers"] = 20, ["firstFlightRisers"] = 20,
                ["treadDepth"] = 250.0, ["landingLength"] = 1000.0,
                ["waistSlabThickness"] = 120.0, ["finishThickness"] = 20.0,
                ["drawRailing"] = false, ["railingType"] = Enum.Parse(Type("Models.StairRailingType"), "Iron"), ["railingHeight"] = 900.0
            };
            object parameters = constructor.Invoke(constructor.GetParameters().Select(p =>
                values.TryGetValue(p.Name, out object value) ? value : Activator.CreateInstance(p.ParameterType)).ToArray());
            object drawing = Type("Geometry.StairSectionGeometry").GetMethod("Create").Invoke(null, new[] { parameters });
            const double rotation = .47;
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"),
                new Point3d(12000, 5000, 150), new Vector3d(Math.Cos(rotation), Math.Sin(rotation), 0));
            var space = (BlockTableRecord)fixture.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            var before = new HashSet<ObjectId>(space.Cast<ObjectId>());
            object service = Activator.CreateInstance(Type("Services.StairDrawingService"));
            service.GetType().GetMethod("Draw").Invoke(service, new[] { db, drawing, placement });
            Dimension[] actual = space.Cast<ObjectId>().Where(id => !before.Contains(id))
                .Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Dimension>().ToArray();
            object[] expected = ((IEnumerable)Property(drawing, "Dimensions")).Cast<object>().ToArray();
            Need(actual.Length == expected.Length && actual.Length > 3, "Missing dimensions in directly drawn section");
            for (int i = 0; i < actual.Length; i++)
            {
                var dimension = (RotatedDimension)actual[i];
                Need(Math.Abs(dimension.Measurement - (double)Property(expected[i], "Measurement")) < 1e-6,
                    "Rotated section dimension differs from preview measurement");
                Need(Math.Abs(dimension.Rotation - rotation - (double)Property(expected[i], "Rotation")) < 1e-6
                    && Math.Abs(dimension.XLine1Point.Z - 150) < 1e-6, "Dimension was not transformed with its section");
            }
            Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\nPASS: loose section dimensions match preview after WCS rotation, translation and nonzero insertion Z.");
        }
    }

    private static int Check(Database db, string shape, double dimscale, double angle, double blockScale, bool obstacle, bool loose,
        bool expectNoFit = false, bool glass = false)
    {
        // Each case runs against the actual plugin assembly and rolls back its entire fixture.
        using (Transaction fixture = db.TransactionManager.StartTransaction())
        {
            db.Dimscale = dimscale;
            Type parametersType = Type("Models.StairSectionParameters");
            ConstructorInfo constructor = parametersType.GetConstructors().Single();
            var values = new Dictionary<string, object>
            {
                ["planType"] = Enum.Parse(Type("Models.StairPlanType"), shape),
                ["floorHeight"] = 3600.0, ["totalRisers"] = 20,
                ["firstFlightRisers"] = shape == "Straight" ? 20 : 10,
                ["treadDepth"] = 250.0, ["landingLength"] = 1000.0,
                ["waistSlabThickness"] = 120.0, ["finishThickness"] = 20.0,
                ["drawRailing"] = true, ["railingType"] = Enum.Parse(Type("Models.StairRailingType"), "Iron"),
                ["railingHeight"] = 900.0, ["planStairWidth"] = 1000.0, ["planLandingDepth"] = 1400.0
            };
            object parameters = constructor.Invoke(constructor.GetParameters().Select(p =>
                values.TryGetValue(p.Name, out object value) ? value : Activator.CreateInstance(p.ParameterType)).ToArray());
            if (glass)
            {
                values["railingType"] = Enum.Parse(Type("Models.StairRailingType"), "Glass");
                parameters = constructor.Invoke(constructor.GetParameters().Select(p =>
                    values.TryGetValue(p.Name, out object value) ? value : Activator.CreateInstance(p.ParameterType)).ToArray());
                object glassOptions = Activator.CreateInstance(Type("Models.GlassRailingOptions"),
                    Enum.Parse(Type("Models.GlassRailingType"), "Frameless"),
                    Enum.Parse(Type("Models.GlassMountType"), "RecessedChannel"), 12.0, 10.0);
                parameters = parametersType.GetMethod("WithGlassOptions").Invoke(parameters, new[] { glassOptions });
            }
            object drawing = Type("Geometry.StairSectionGeometry").GetMethod("Create").Invoke(null, new[] { parameters });
            object placement = Activator.CreateInstance(Type("Interaction.StairPlacement"), Point3d.Origin, Vector3d.XAxis);
            object drawingService = Activator.CreateInstance(Type("Services.StairDrawingService"));
            ObjectId sourceId = (ObjectId)drawingService.GetType().GetMethod("DrawAsBlock", InstanceMethods)
                .Invoke(drawingService, new[] { db, drawing, placement, parameters });
            var source = (BlockReference)fixture.GetObject(sourceId, OpenMode.ForWrite);
            var sourceRecord = (BlockTableRecord)fixture.GetObject(source.BlockTableRecord, OpenMode.ForRead);
            var sectionDimensions = sourceRecord.Cast<ObjectId>().Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Dimension>().ToArray();
            Need(sectionDimensions.Length == ((IEnumerable)Property(drawing, "Dimensions")).Cast<object>().Count(), "CAD dimensions differ from the preview model");
            Need(sectionDimensions.Any(d => Math.Abs(d.Measurement - 3600) < 1e-6)
                && sectionDimensions.All(d => d.Layer == "STAIR-SECTION-DIM" && Math.Abs(d.Dimlfac - 1) < 1e-9 && d.DimfxlenOn),
                "Invalid native section dimensions or measurements");
            source.Rotation = angle;
            source.ScaleFactors = new Scale3d(blockScale);
            if (loose)
            {
                var exploded = new DBObjectCollection();
                source.Explode(exploded);
                var ids = new ObjectIdCollection();
                var space = (BlockTableRecord)fixture.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                foreach (Entity entity in exploded)
                {
                    try { space.AppendEntity(entity); fixture.AddNewlyCreatedDBObject(entity, true); ids.Add(entity.ObjectId); }
                    finally { if (entity.ObjectId.IsNull) entity.Dispose(); }
                }
                source.Erase();
                sourceId = (ObjectId)Type("Services.StairDetailService").GetMethod("CreateTemporarySource")
                    .Invoke(null, new object[] { db, ids });
                source = (BlockReference)fixture.GetObject(sourceId, OpenMode.ForRead);
            }
            if (obstacle)
            {
                Extents3d bounds = source.GeometricExtents;
                var space = (BlockTableRecord)fixture.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                var line = new Line(new Point3d(bounds.MaxPoint.X + 1000, bounds.MinPoint.Y - 5000, 0),
                    new Point3d(bounds.MaxPoint.X + 1000, bounds.MaxPoint.Y + 5000, 0));
                space.AppendEntity(line); fixture.AddNewlyCreatedDBObject(line, true);
            }
            object service = Activator.CreateInstance(Type("Services.StairDetailService"));
            var owner = (BlockTableRecord)fixture.GetObject(source.OwnerId, OpenMode.ForRead);
            int beforeCount = owner.Cast<ObjectId>().Count();
            var styleTable = (DimStyleTable)fixture.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            var beforeStyles = new HashSet<ObjectId>(styleTable.Cast<ObjectId>());
            var timer = Stopwatch.StartNew();
            object result;
            try { result = service.GetType().GetMethod("CreateAutomatic").Invoke(service, new object[] { db, sourceId }); }
            catch (TargetInvocationException error) when (expectNoFit && error.InnerException is InvalidOperationException)
            {
                var remainingBlocks = (BlockTable)fixture.GetObject(db.BlockTableId, OpenMode.ForRead);
                Need(!remainingBlocks.Cast<ObjectId>().Any(id => ((BlockTableRecord)fixture.GetObject(id, OpenMode.ForRead)).Name.StartsWith("STAIR_DETAIL_")),
                    "Failed layout left snapshot blocks behind");
                var remainingStyles = (DimStyleTable)fixture.GetObject(db.DimStyleTableId, OpenMode.ForRead);
                Need(beforeStyles.SetEquals(remainingStyles.Cast<ObjectId>()),
                    "Failed layout left dimension styles behind");
                Need(!source.IsErased && Math.Abs(db.Dimscale - dimscale) < 1e-9, "Failed layout changed its source or DIMSCALE");
                Need(owner.Cast<ObjectId>().Count() == beforeCount, "Failed layout left annotations behind");
                Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\nPASS: oversized detail column rejected; all trial snapshots and styles rolled back.");
                return 0;
            }
            Need(!expectNoFit, "Oversized detail column unexpectedly fit A3");
            int scale = (int)Property(result, "SheetScale");
            Extents3d overall = (Extents3d)Property(result, "Bounds");
            Need(scale % 5 == 0, "Sheet scale is not a multiple of five");
            Need(overall.MaxPoint.X - overall.MinPoint.X <= 420 * scale + 1e-5
                && overall.MaxPoint.Y - overall.MinPoint.Y <= 297 * scale + 1e-5, "Final composition does not fit A3");
            Need(Math.Abs(db.Dimscale - dimscale) < 1e-9, "Plugin changed DIMSCALE");
            var details = ((IEnumerable)Property(result, "Details")).Cast<object>().ToArray();
            ObjectId[] idsInDetails = details.SelectMany(d => ((IEnumerable)Property(d, "DetailEntityIds")).Cast<ObjectId>()).ToArray();
            var dimensions = idsInDetails.Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Dimension>().ToArray();
            Need(dimensions.Length == 4, "Expected four tread dimensions");
            foreach (Dimension dim in dimensions)
            {
                Need(Math.Abs(dim.Dimscale - scale) < 1e-9 && Math.Abs(dim.Dimtxt - 2) < 1e-9, "Incorrect dimension text scale");
                Need(dim.DimfxlenOn && Math.Abs(dim.Dimfxlen - 6) < 1e-9 && !dim.Dimblk.IsNull, "Missing Callout extension lines or tick");
                Need(Math.Abs(dim.Dimlfac - 10.0 / scale) < 1e-9, "Incorrect detail measurement factor");
                // AutoCAD's Measurement already incorporates the dimension's linear factor.
                double measurement = dim.Measurement;
                Need(Math.Abs(measurement - 250 * blockScale) < .001 || Math.Abs(measurement - 180 * blockScale) < .001,
                    "Dimension no longer measures the source geometry: Measurement=" + dim.Measurement
                        + ", Dimlfac=" + dim.Dimlfac + ", sheet=" + scale);
            }
            var labels = idsInDetails.Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<MText>().ToArray();
            Need(labels.Count(t => t.Contents.StartsWith("CHI TIẾT")) == 2, "Missing detail titles");
            foreach (MText label in labels)
                Need(Math.Abs(label.TextHeight - scale * (label.Contents.StartsWith("CHI TIẾT") ? 4 : 2)) < 1e-9,
                    "Incorrect title or note height");
            var annotationIds = idsInDetails.Concat(details.SelectMany(d => ((IEnumerable)Property(d, "SourceEntityIds")).Cast<ObjectId>()));
            Circle[] bubbles = annotationIds.Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Circle>()
                .Where(c => c.Layer == "STAIR-DETAIL-NOTE").ToArray();
            Need(bubbles.Length == 4 && bubbles.All(c => Math.Abs(c.Radius - 6 * scale) < 1e-9), "Incorrect callout symbol scale");
            var blocks = (BlockTable)fixture.GetObject(db.BlockTableId, OpenMode.ForRead);
            Need(blocks.Cast<ObjectId>().Count(id => ((BlockTableRecord)fixture.GetObject(id, OpenMode.ForRead)).Name.StartsWith("STAIR_DETAIL_")) == 2,
                "Rejected trial left snapshot blocks behind");
            var styles = (DimStyleTable)fixture.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            var expectedStyles = new HashSet<ObjectId>(beforeStyles) { styles["STAIR-DETAIL-CALLOUT-" + scale] };
            Need(expectedStyles.SetEquals(styles.Cast<ObjectId>()),
                "Rejected trial left dimension styles behind");
            foreach (object detail in details)
            {
                var block = (BlockReference)fixture.GetObject((ObjectId)Property(detail, "BlockId"), OpenMode.ForRead);
                var snapshot = (BlockTableRecord)fixture.GetObject(block.BlockTableRecord, OpenMode.ForRead);
                Need(!snapshot.Cast<ObjectId>().Select(id => fixture.GetObject(id, OpenMode.ForRead)).OfType<Entity>()
                    .Any(e => e.Layer == "STAIR-SECTION-DIM" || e.Layer == "STAIR-SECTION-LEVEL"), "Section annotations leaked into the cropped detail");
            }
            var groups = (DBDictionary)fixture.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
            int groupCount = 0;
            foreach (DBDictionaryEntry entry in groups)
                if (entry.Key.StartsWith("STAIR_DETAIL_SET_")) groupCount++;
            Need(groupCount == 2, "Incorrect automatic group count");
            Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage(
                "\nPASS: {0}, dimscale={1}, block={2}, angle={3:0.##}, obstacle={4}, loose={5}: A3 1:{6}, bounds {7:0.##}x{8:0.##}, {9} ms.",
                shape, dimscale, blockScale, angle, obstacle, loose, scale,
                overall.MaxPoint.X - overall.MinPoint.X, overall.MaxPoint.Y - overall.MinPoint.Y, timer.ElapsedMilliseconds);
            return scale;
        }
    }

    private static Type Type(string name) => Plugin.GetType("StairDrawer." + name, true);
    private static object Property(object value, string name) => value.GetType().GetProperty(name).GetValue(value);
    private static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
