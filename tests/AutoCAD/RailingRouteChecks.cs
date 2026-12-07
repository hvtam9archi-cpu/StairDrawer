using System;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

internal static class RailingRouteChecks
{
    internal static int Run(Assembly plugin, Database database)
    {
        int cases = 0;
        foreach (string input in new[] { "LINE", "PLINE", "CLOSED", "CIRCLE", "ARC", "POLY2D", "3DPOLY" })
        foreach (string style in new[] { "Ramp", "Stair" })
        {
            using (Transaction tx = database.TransactionManager.StartTransaction())
            {
                var space = (BlockTableRecord)tx.GetObject(database.CurrentSpaceId, OpenMode.ForWrite);
                Point3d origin = new Point3d(1200000, -3400000, 125);
                Entity source = AddSource(input, origin, space, tx);
                var before = space.Cast<ObjectId>().ToHashSet();
                object[] picked = Route(plugin, source);
                var insertion = (Point3d)picked[1].GetType().GetProperty("Origin").GetValue(picked[1]);
                Require(Math.Abs(insertion.Z - origin.Z) < .001, "The plan lost the source elevation: " + input);
                object plan = Model(plugin, "CreatePlan", picked[0], style);
                Draw(plugin, database, plan, picked[1]);

                Polyline[] output = space.Cast<ObjectId>().Where(id => !before.Contains(id))
                    .Select(id => tx.GetObject(id, OpenMode.ForRead)).OfType<Polyline>()
                    .Where(polyline => polyline.Layer == "STAIR-RAILING").ToArray();
                Require(output.Length > 5 && output.All(polyline => polyline.Closed
                    && polyline.ConstantWidth == 0 && Math.Abs(polyline.Elevation - origin.Z) < .001
                    && Enumerable.Range(0, polyline.NumberOfVertices).All(i =>
                        polyline.GetStartWidthAt(i) == 0 && polyline.GetEndWidthAt(i) == 0)),
                    "Plan members were not output as separate zero-width, closed polylines: " + input);
                Require(space.Cast<ObjectId>().Where(id => !before.Contains(id))
                    .Select(id => tx.GetObject(id, OpenMode.ForRead)).OfType<Leader>()
                    .Any(leader => leader.HasArrowHead && !leader.Annotation.IsNull),
                    "Plan is missing a linked material note: " + input);
                if (input == "CIRCLE")
                {
                    double expectedRadius = style == "Ramp" ? 20 : 25;
                    double[] radii = output.SelectMany(polyline => Enumerable.Range(0, polyline.NumberOfVertices)
                        .Where(i => Math.Abs(polyline.GetBulgeAt(i)) > 1e-6)
                        .Select(i => GetRadius(polyline, i))).ToArray();
                    Require(radii.Any(r => Math.Abs(r - (1600 - expectedRadius)) < .001)
                        && radii.Any(r => Math.Abs(r - (1600 + expectedRadius)) < .001),
                        "CIRCLE rail faces lost their exact native radii: " + style);
                }
                if (input == "ARC" || input == "PLINE" || input == "POLY2D")
                    Require(output.Any(polyline => Enumerable.Range(0, polyline.NumberOfVertices)
                        .Any(i => Math.Abs(polyline.GetBulgeAt(i)) > 1e-6 && GetRadius(polyline, i) > 100)),
                        "Arc spans were flattened: " + input);

                var previous = space.Cast<ObjectId>().ToHashSet();
                object elevation = Model(plugin, "CreateElevation", picked[0], style);
                Point3d at = origin + new Vector3d(0, -6000, 0);
                Draw(plugin, database, elevation, Placement(plugin, at));
                Require(space.Cast<ObjectId>().Where(id => !previous.Contains(id))
                    .Select(id => tx.GetObject(id, OpenMode.ForRead)).OfType<Polyline>()
                    .Count(polyline => polyline.Layer == "STAIR-RAILING") > 5, "Developed elevation missing components");
                Require(space.Cast<ObjectId>().Where(id => !previous.Contains(id))
                    .Select(id => tx.GetObject(id, OpenMode.ForRead)).OfType<Leader>()
                    .Any(leader => leader.HasArrowHead && !leader.Annotation.IsNull), "Developed elevation is missing a linked material note");
                Require(!source.IsErased && source.OwnerId == database.CurrentSpaceId, "Original route was changed");
            }
            cases++;
        }
        return cases;
    }

    internal static void AddExamples(Assembly plugin, Database database)
    {
        string[] examples = { "LINE", "PLINE", "CIRCLE", "ARC" };
        foreach (string example in examples)
        {
            int index = Array.IndexOf(examples, example);
            Point3d origin = new Point3d(65000 + 18000 * (index % 2), -10500 * (index / 2), 0);
            using (Transaction tx = database.TransactionManager.StartTransaction())
            {
                var space = (BlockTableRecord)tx.GetObject(database.CurrentSpaceId, OpenMode.ForWrite);
                Entity source = AddSource(example, origin, space, tx);
                object[] picked = Route(plugin, source);
                string style = index % 2 == 0 ? "Ramp" : "Stair";
                Draw(plugin, database, Model(plugin, "CreatePlan", picked[0], style), picked[1]);
                Draw(plugin, database, Model(plugin, "CreateElevation", picked[0], style),
                    Placement(plugin, origin - new Vector3d(0, 4400, 0)));
                var label = new DBText { Position = origin + new Vector3d(0, 4300, 0), Height = 190,
                    TextString = "RAILDRAW - " + example + (style == "Ramp" ? " - INOX RAMP" : " - SAT NAN DUNG"),
                    Layer = "ABC_A_Text" };
                space.AppendEntity(label);
                tx.AddNewlyCreatedDBObject(label, true);
                tx.Commit();
            }
        }
    }

    private static double GetRadius(Polyline polyline, int index)
    {
        using (CircularArc2d arc = polyline.GetArcSegment2dAt(index))
            return arc.Radius;
    }

    private static Entity AddSource(string kind, Point3d at, BlockTableRecord space, Transaction tx)
    {
        Entity entity;
        switch (kind)
        {
            case "LINE":
                entity = new Line(at, at + new Vector3d(3600, 340, 300));
                break;
            case "CIRCLE":
                entity = new Circle(at + new Vector3d(1800, 1200, 0), -Vector3d.ZAxis, 1600);
                break;
            case "ARC":
                entity = new Arc(at + new Vector3d(1800, 1200, 0), Vector3d.ZAxis, 1600, .2, 4.9);
                break;
            case "POLY2D":
                entity = new Polyline2d(Poly2dType.SimplePoly,
                    new Point3dCollection(new[] { at, at + new Vector3d(2500, 0, 0), at + new Vector3d(4900, 1600, 0) }),
                    at.Z, false, 0, 0, new DoubleCollection(new[] { .3, 0, 0 }));
                break;
            case "3DPOLY":
                entity = new Polyline3d(Poly3dType.SimplePoly,
                    new Point3dCollection(new[] { at, at + new Vector3d(1800, 0, 150), at + new Vector3d(3500, 700, 280) }), false);
                break;
            default:
                var poly = new Polyline { Elevation = at.Z, Closed = kind == "CLOSED" };
                poly.AddVertexAt(0, new Point2d(at.X, at.Y), poly.Closed ? 0 : .3, 0, 0);
                poly.AddVertexAt(1, new Point2d(at.X + 2600, at.Y), 0, 0, 0);
                poly.AddVertexAt(2, new Point2d(at.X + (poly.Closed ? 2600 : 4700), at.Y + 1800), 0, 0, 0);
                if (poly.Closed) poly.AddVertexAt(3, new Point2d(at.X, at.Y + 1800), 0, 0, 0);
                entity = poly;
                break;
        }
        space.AppendEntity(entity);
        tx.AddNewlyCreatedDBObject(entity, true);
        return entity;
    }

    private static object[] Route(Assembly plugin, Entity source)
    {
        object[] args = { source, null };
        object route = Type(plugin, "Interaction.RailingRouteInteraction").GetMethod("CreateRoute",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        return new[] { route, args[1] };
    }

    private static object Model(Assembly plugin, string method, object route, string style)
        => Type(plugin, "Geometry.RouteRailingGeometry").GetMethod(method)
            .Invoke(null, new[] { route, Enum.Parse(Type(plugin, "Models.RouteRailingStyle"), style) });

    private static object Placement(Assembly plugin, Point3d point)
        => Activator.CreateInstance(Type(plugin, "Interaction.StairPlacement"), point, Vector3d.XAxis);

    private static void Draw(Assembly plugin, Database database, object model, object placement)
    {
        var service = Activator.CreateInstance(Type(plugin, "Services.StairDrawingService"));
        service.GetType().GetMethod("Draw").Invoke(service, new[] { database, model, placement });
    }

    private static Type Type(Assembly plugin, string name) => plugin.GetType("StairDrawer." + name, true);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
