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
        private RampParameters _previous;
        private StairDrawingMode _previousDrawingMode = StairDrawingMode.Plan;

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
                if (parameters.LayoutType == RampLayoutType.UserPath
                    && !RampInteraction.TryGetPath(document.Database, document.Editor, out path, out pathElevation)) return;
                RampLayout layout = RampGeometry.CreateLayout(parameters, path);
                bool plan = window.DrawingMode == StairDrawingMode.Plan;
                DrawingModel drawing = plan ? RampGeometry.CreatePlan(layout) : RampGeometry.CreateSection(layout);
                string label = plan ? "mặt bằng" : "mặt cắt triển khai";
                StairPlacement placement;
                if (plan && path != null) placement = new StairPlacement(new Point3d(0, 0, pathElevation), Vector3d.XAxis);
                else if (!RampInteraction.TryGetPlacement(document.Editor, label, out placement)) return;
                int count = new StairDrawingService().Draw(document.Database, drawing, placement);
                _previous = parameters;
                _previousDrawingMode = window.DrawingMode;
                document.Editor.WriteMessage("\nĐã vẽ {0} đường dốc: {1} đối tượng; chênh cao {2:0.#} mm; độ dốc 1:{3:0.##}.",
                    label, count, parameters.Rise, layout.ActualSlopeDenominator);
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
