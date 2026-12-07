using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using StairDrawer.Models;

namespace StairDrawer.Interaction
{
    internal static class RailingRouteInteraction
    {
        private const double Tolerance = .001;

        public static bool TryPickPoints(Editor editor, out RailingRoute route, out StairPlacement placement)
        {
            route = null;
            placement = null;
            PromptPointResult first = editor.GetPoint(new PromptPointOptions("\nChọn điểm đầu tim lan can: "));
            if (first.Status != PromptStatus.OK) return false;

            // Editor.GetPoint supplies UCS values. Keep the rubber-band base point in UCS
            // and transform picked coordinates once before building the route.
            var worldPoints = new List<Point3d> { first.Value.TransformBy(editor.CurrentUserCoordinateSystem) };
            bool closed = false;
            while (true)
            {
                bool canClose = worldPoints.Count >= 3;
                var options = new PromptPointOptions(canClose
                    ? "\nChọn điểm tiếp theo hoặc [Khep] <Enter để kết thúc>: "
                    : worldPoints.Count == 2 ? "\nChọn điểm tiếp theo <Enter để kết thúc>: "
                    : "\nChọn điểm thứ hai: ")
                {
                    AllowNone = worldPoints.Count >= 2,
                    AppendKeywordsToMessage = false,
                    UseBasePoint = true,
                    UseDashedLine = true,
                    BasePoint = worldPoints.Last().TransformBy(editor.CurrentUserCoordinateSystem.Inverse())
                };
                if (canClose) options.Keywords.Add("Khep");
                PromptPointResult result = editor.GetPoint(options);
                if (result.Status == PromptStatus.None && worldPoints.Count >= 2) break;
                if (result.Status == PromptStatus.Keyword && result.StringResult == "Khep")
                {
                    closed = true;
                    break;
                }
                if (result.Status != PromptStatus.OK) return false;

                Point3d point = result.Value.TransformBy(editor.CurrentUserCoordinateSystem);
                if (PlanDistance(worldPoints.Last(), point) <= Tolerance)
                {
                    editor.WriteMessage("\nĐoạn tuyến cần hai điểm khác nhau trên mặt bằng.");
                    continue;
                }
                if (canClose && PlanDistance(worldPoints[0], point) <= Tolerance)
                {
                    if (point.DistanceTo(worldPoints[0]) > Tolerance)
                    {
                        editor.WriteMessage("\nĐiểm khép phải cùng cao độ với điểm đầu.");
                        continue;
                    }
                    closed = true;
                    break;
                }
                worldPoints.Add(point);
            }
            route = LocalRoute(worldPoints, null, closed, out placement);
            return true;
        }

        public static bool TryPickCurve(Database database, Editor editor, out RailingRoute route, out StairPlacement placement)
        {
            route = null;
            placement = null;
            var options = new PromptEntityOptions("\nChọn LINE, PLINE, CIRCLE hoặc ARC làm tim lan can: ");
            options.SetRejectMessage("\nChọn LINE, PLINE, CIRCLE hoặc ARC.");
            options.AddAllowedClass(typeof(Line), true);
            options.AddAllowedClass(typeof(Polyline), true);
            options.AddAllowedClass(typeof(Polyline2d), true);
            options.AddAllowedClass(typeof(Polyline3d), true);
            options.AddAllowedClass(typeof(Circle), true);
            options.AddAllowedClass(typeof(Arc), true);
            PromptEntityResult result = editor.GetEntity(options);
            if (result.Status != PromptStatus.OK) return false;

            using (Transaction transaction = database.TransactionManager.StartOpenCloseTransaction())
            {
                ObjectId id = result.ObjectId;
                if (id.IsNull || !id.IsValid || id.IsErased || id.Database != database)
                    throw new ArgumentException("Đường dẫn không còn hợp lệ trong bản vẽ hiện tại.");
                var entity = transaction.GetObject(id, OpenMode.ForRead) as Entity;
                if (entity == null || entity.OwnerId != database.CurrentSpaceId)
                    throw new ArgumentException("Chọn đường dẫn trong không gian bản vẽ đang hoạt động.");

                route = CreateRoute(entity, out placement);
            }
            return true;
        }

        // Snapshot source geometry. Neither the curve nor its vertices are modified.
        internal static RailingRoute CreateRoute(Entity entity, out StairPlacement placement)
        {
            if (entity is Line line)
                return LocalRoute(new[] { line.StartPoint, line.EndPoint }, null, false, out placement);
            if (entity is Polyline lightweight)
            {
                var points = new List<Point3d>();
                var bulges = new List<double>();
                for (int i = 0; i < lightweight.NumberOfVertices; i++)
                {
                    points.Add(lightweight.GetPoint3dAt(i));
                    bulges.Add(lightweight.GetBulgeAt(i));
                }
                return LocalPolyline(points, bulges, lightweight.Normal, lightweight.Closed, out placement);
            }
            if (entity is Polyline2d legacy)
            {
                if (legacy.PolyType != Poly2dType.SimplePoly)
                    throw new ArgumentException("PLINE kiểu Fit hoặc Spline không được hỗ trợ. Chọn PLINE gồm đoạn thẳng và cung tròn.");
                Transaction transaction = VertexTransaction(legacy);
                var points = new List<Point3d>();
                var bulges = new List<double>();
                foreach (ObjectId id in legacy)
                {
                    var vertex = (Vertex2d)transaction.GetObject(id, OpenMode.ForRead);
                    points.Add(legacy.VertexPosition(vertex));
                    bulges.Add(vertex.Bulge);
                }
                return LocalPolyline(points, bulges, legacy.Normal, legacy.Closed, out placement);
            }
            if (entity is Polyline3d spatial)
            {
                if (spatial.PolyType != Poly3dType.SimplePoly)
                    throw new ArgumentException("3DPOLY phải gồm các đoạn thẳng.");
                Transaction transaction = VertexTransaction(spatial);
                var points = new List<Point3d>();
                foreach (ObjectId id in spatial)
                    points.Add(((PolylineVertex3d)transaction.GetObject(id, OpenMode.ForRead)).Position);
                return LocalRoute(points, null, spatial.Closed, out placement);
            }
            if (entity is Circle circle)
            {
                double winding = CircularWinding(circle.Normal);
                Point3d center = circle.Center;
                double radius = circle.Radius;
                var points = new[]
                {
                    center + new Vector3d(radius, 0, 0),
                    center + new Vector3d(0, winding * radius, 0),
                    center + new Vector3d(-radius, 0, 0),
                    center + new Vector3d(0, -winding * radius, 0)
                };
                return LocalRoute(points, Enumerable.Repeat(winding * Math.Tan(Math.PI / 8), 4), true, out placement);
            }
            if (entity is Arc arc)
            {
                double winding = CircularWinding(arc.Normal);
                // Split long sweeps at the actual arc midpoint so each bulge remains well conditioned.
                int divisions = arc.TotalAngle > Math.PI + 1e-10 ? 2 : 1;
                var points = new List<Point3d> { arc.StartPoint };
                for (int i = 1; i < divisions; i++)
                    points.Add(arc.GetPointAtDist(arc.Length * i / divisions));
                points.Add(arc.EndPoint);
                var bulges = Enumerable.Repeat(winding * Math.Tan(arc.TotalAngle / (4 * divisions)), divisions)
                    .Concat(new[] { 0.0 });
                return LocalRoute(points, bulges, false, out placement);
            }
            throw new ArgumentException("Đường dẫn phải là LINE, PLINE, CIRCLE hoặc ARC.");
        }

        private static Transaction VertexTransaction(Entity polyline)
            => polyline.Database?.TransactionManager.TopTransaction
                ?? throw new ArgumentException("PLINE kiểu cũ phải nằm trong bản vẽ đang mở.");

        private static RailingRoute LocalPolyline(List<Point3d> points, List<double> bulges, Vector3d normal,
            bool closed, out StairPlacement placement)
        {
            if (points.Count > 2 && points[0].DistanceTo(points[points.Count - 1]) <= 1e-8)
            {
                // A PLINE may return to its start with a repeated last vertex instead of its Closed flag.
                points.RemoveAt(points.Count - 1);
                bulges.RemoveAt(bulges.Count - 1);
                closed = true;
            }
            if (!closed && bulges.Count > 0) bulges[bulges.Count - 1] = 0;
            if (bulges.Any(bulge => Math.Abs(bulge) > 1e-12) && CircularWinding(normal) < 0)
                for (int i = 0; i < bulges.Count; i++) bulges[i] = -bulges[i];
            return LocalRoute(points, bulges, closed, out placement);
        }

        private static double CircularWinding(Vector3d normal)
        {
            if (Math.Abs(normal.X) > 1e-9 || Math.Abs(normal.Y) > 1e-9)
                throw new ArgumentException("Cung tròn và đường tròn phải song song mặt phẳng WCS XY.");
            return normal.Z < 0 ? -1 : 1;
        }

        private static RailingRoute LocalRoute(IReadOnlyList<Point3d> points, IEnumerable<double> bulges, bool closed,
            out StairPlacement placement)
        {
            if (points.Count < 2)
                throw new ArgumentException("Tuyến lan can phải có ít nhất hai điểm.");
            Point3d origin = points[0];
            var route = new RailingRoute(points.Select(point => new Point2(point.X - origin.X, point.Y - origin.Y)),
                bulges, closed, points.Select(point => point.Z - origin.Z));
            placement = new StairPlacement(origin, Vector3d.XAxis);
            return route;
        }

        private static double PlanDistance(Point3d a, Point3d b)
            => new Point2(b.X - a.X, b.Y - a.Y).Length;
    }
}
