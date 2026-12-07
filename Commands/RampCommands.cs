using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using StairDrawer.Geometry;
using StairDrawer.Interaction;
using StairDrawer.Models;
using StairDrawer.Services;
using StairDrawer.UI;
using AutoCADException = Autodesk.AutoCAD.Runtime.Exception;

namespace StairDrawer.Commands
{
    public sealed class RampCommands
    {
        private RampConfigurationWindow.Inputs _previous;
        private RampDrawingMode _previousDrawingMode = RampDrawingMode.Plan;

        [CommandMethod(CommandNames.Ramp, CommandFlags.Modal)]
        public void DrawRamp()
        {
            Document document = Application.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                var window = new RampConfigurationWindow(_previous, _previousDrawingMode);
                if (Application.ShowModalWindow(window) != true || window.Parameters == null) return;
                RampParameters parameters = window.Parameters;
                IReadOnlyList<Point2> path = null;
                double pathElevation = 0;
                bool floor = window.DrawingMode == RampDrawingMode.FloorDetail;
                bool detail = window.DrawingMode == RampDrawingMode.RailingDetail || floor;
                if (!detail && parameters.LayoutType == RampLayoutType.UserPath
                    && !RampInteraction.TryGetPath(document.Database, document.Editor, out path, out pathElevation)) return;
                RampLayout layout = detail ? null : RampGeometry.CreateLayout(parameters, path);
                if (layout != null) parameters = layout.Parameters;
                bool plan = window.DrawingMode == RampDrawingMode.Plan;
                DrawingModel drawing = floor ? RampFloorDetailGeometry.Create(parameters) : detail ? RampDetailGeometry.Create(parameters)
                    : plan ? RampGeometry.CreatePlan(layout) : RampGeometry.CreateSection(layout);
                string label = floor ? "chi tiết cấu tạo sàn dốc" : detail ? "chi tiết lan can" : plan ? "mặt bằng" : "mặt cắt triển khai";
                StairPlacement placement;
                if (plan && path != null) placement = new StairPlacement(new Point3d(0, 0, pathElevation), Vector3d.XAxis);
                else if (!RampInteraction.TryGetPlacement(document.Editor, label, out placement)) return;
                int count = new StairDrawingService().Draw(document.Database, drawing, placement);
                _previous = window.RememberInputs();
                _previousDrawingMode = window.DrawingMode;
                if (floor) document.Editor.WriteMessage("\nĐã vẽ chi tiết cấu tạo sàn dốc: {0} đối tượng; sàn nền BTCT ngang dày {1} mm; phần tạo dốc dày tăng dần; hoàn thiện {2}.",
                    count, parameters.SlabThickness, parameters.FloorFinish == RampFloorFinish.RoughStone ? "đá nhám 20 + vữa lót 20" : "vữa xi măng nhám 20");
                else if (detail) document.Editor.WriteMessage("\nĐã vẽ chi tiết lan can ramp: {0} đối tượng; tay vịn Ø40, cao 700/900; {1}.", count,
                    parameters.HasKerb ? "gờ 150×100, trụ trên gờ" : "không gờ, trụ trên mặt hoàn thiện");
                else document.Editor.WriteMessage("\nĐã vẽ {0} đường dốc: {1} đối tượng; chênh cao {2:0.###} mm; độ dốc cố định 1:12.{3}",
                    label, count, parameters.Rise, path == null ? "" : " Chênh cao tính theo tuyến đã chọn sau khi trừ chiếu nghỉ.");
            }
            catch (AutoCADException error) { Report(document, "lỗi AutoCAD", error); }
            catch (System.Exception error) { Report(document, "không thể vẽ", error); }
        }

        private static void Report(Document document, string context, System.Exception error)
        {
            Trace.TraceError("{0} in drawing '{1}': {2}", CommandNames.Ramp, document.Name, error);
            document.Editor.WriteMessage("\n{0} {1}: {2}", CommandNames.Ramp, context, error.Message);
        }
    }
}
