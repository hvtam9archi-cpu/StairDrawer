using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using StairDrawer.Models;

namespace StairDrawer.Interaction
{
    internal static class RampInteraction
    {
        // Snapshot WCS XY coordinates only. No DBObject survives the read transaction.
        public static bool TryGetPath(Database database, Editor editor, out IReadOnlyList<Point2> points, out double elevation)
        {
            points = null; elevation = 0;
            var options = new PromptEntityOptions("\nChọn tim đường dốc (LINE / polyline hở, đỉnh đầu là chân dốc): ");
            options.SetRejectMessage("\nChọn LINE hoặc lightweight polyline có các đoạn thẳng.");
            options.AddAllowedClass(typeof(Line), true); options.AddAllowedClass(typeof(Polyline), true);
            PromptEntityResult result = editor.GetEntity(options);
            if (result.Status != PromptStatus.OK) return false;
            var snapshot = new List<Point2>();
            using (Transaction transaction = database.TransactionManager.StartOpenCloseTransaction())
            {
                ObjectId id = result.ObjectId;
                if (id.IsNull || !id.IsValid || id.IsErased || id.Database != database)
                    throw new ArgumentException("Đường dẫn không còn hợp lệ trong bản vẽ hiện tại.");
                Entity entity = transaction.GetObject(id, OpenMode.ForRead) as Entity;
                if (entity == null || entity.OwnerId != database.CurrentSpaceId)
                    throw new ArgumentException("Chọn đường dẫn trong không gian bản vẽ đang hoạt động.");
                if (entity is Line line)
                {
                    if (Math.Abs(line.StartPoint.Z - line.EndPoint.Z) > .001)
                        throw new ArgumentException("LINE phải nằm trên mặt phẳng WCS XY, có cùng cao độ Z ở hai đầu.");
                    elevation = line.StartPoint.Z;
                    snapshot.Add(new Point2(line.StartPoint.X, line.StartPoint.Y));
                    snapshot.Add(new Point2(line.EndPoint.X, line.EndPoint.Y));
                }
                else if (entity is Polyline polyline)
                {
                    if (polyline.Closed || polyline.NumberOfVertices < 2 || polyline.NumberOfVertices > 64)
                        throw new ArgumentException("Polyline phải hở và có từ 2 đến 64 đỉnh.");
                    if (Math.Abs(Math.Abs(polyline.Normal.DotProduct(Vector3d.ZAxis)) - 1) > 1e-9)
                        throw new ArgumentException("Polyline phải nằm trên mặt phẳng song song WCS XY.");
                    elevation = polyline.GetPoint3dAt(0).Z;
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        if (i < polyline.NumberOfVertices - 1 && Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                            throw new ArgumentException("Đường dẫn có cung tròn. Hãy dùng polyline gồm các đoạn thẳng để xác định chiếu nghỉ tại các góc.");
                        Point3d point = polyline.GetPoint3dAt(i);
                        snapshot.Add(new Point2(point.X, point.Y));
                    }
                }
                else throw new ArgumentException("Đường dẫn phải là LINE hoặc lightweight polyline.");
            }
            var directionOptions = new PromptKeywordOptions("\nHướng đi lên [Giu/Dao] <Giu>: ") { AllowNone = true };
            directionOptions.Keywords.Add("Giu"); directionOptions.Keywords.Add("Dao");
            directionOptions.Keywords.Default = "Giu";
            PromptResult direction = editor.GetKeywords(directionOptions);
            if (direction.Status != PromptStatus.OK && direction.Status != PromptStatus.None) return false;
            if (direction.StringResult == "Dao") snapshot.Reverse();
            points = snapshot.AsReadOnly();
            return true;
        }

        public static bool TryGetPlacement(Editor editor, string label, out StairPlacement placement)
        {
            editor.WriteMessage("\nĐặt {0} đường dốc.", label);
            return StairInteraction.TryGetPlacement(editor, out placement);
        }
    }
}
