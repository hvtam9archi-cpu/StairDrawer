using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using StairDrawer.Geometry;
using StairDrawer.Interaction;
using StairDrawer.Models;
using StairDrawer.Services;

namespace StairDrawer.Commands
{
    public sealed class RailingCommands
    {
        [CommandMethod(CommandNames.Railing, CommandFlags.Modal)]
        public void DrawRailing()
        {
            Document document = Application.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            Editor editor = document.Editor;
            try
            {
                PromptResult source = Choose(editor, "\nTuyến lan can: chọn đường có sẵn hoặc bấm điểm [CoSan/Diem] <CoSan>: ", "CoSan", "Diem");
                if (!Accepted(source.Status)) return;
                PromptResult style = Choose(editor, "\nMẫu inox ramp hoặc sắt nan đứng [Inox/Sat] <Inox>: ", "Inox", "Sat");
                if (!Accepted(style.Status)) return;
                var railingStyle = style.StringResult == "Sat" ? RouteRailingStyle.Stair : RouteRailingStyle.Ramp;

                RailingRoute route;
                StairPlacement planPlacement;
                bool hasRoute = source.StringResult == "Diem"
                    ? RailingRouteInteraction.TryPickPoints(editor, out route, out planPlacement)
                    : RailingRouteInteraction.TryPickCurve(document.Database, editor, out route, out planPlacement);
                if (!hasRoute) return;

                DrawingModel plan = RouteRailingGeometry.CreatePlan(route, railingStyle);
                var drawings = new List<StairDrawingPlacement> { new StairDrawingPlacement(plan, planPlacement) };
                var options = new PromptPointOptions("\nChọn vị trí mặt đứng triển khai hoặc Enter để chỉ vẽ mặt bằng: ")
                {
                    AllowNone = true
                };
                PromptPointResult insertion = editor.GetPoint(options);
                if (!Accepted(insertion.Status)) return;
                if (insertion.Status == PromptStatus.OK)
                {
                    Point3d origin = insertion.Value.TransformBy(editor.CurrentUserCoordinateSystem);
                    var placement = new StairPlacement(origin, Vector3d.XAxis);
                    drawings.Add(new StairDrawingPlacement(RouteRailingGeometry.CreateElevation(route, railingStyle), placement));
                }

                new StairDrawingService().DrawBatch(document.Database, drawings);
                editor.WriteMessage(drawings.Count == 2
                    ? "\nĐã vẽ mặt bằng và mặt đứng triển khai lan can."
                    : "\nĐã vẽ mặt bằng lan can.");
            }
            catch (System.ArgumentException error)
            {
                editor.WriteMessage("\nRAILDRAW: {0}", error.Message);
            }
            catch (System.Exception error)
            {
                Trace.TraceError("{0} in drawing '{1}': {2}", CommandNames.Railing, document.Name, error);
                editor.WriteMessage("\nRAILDRAW: {0}", error.Message);
            }
        }

        private static bool Accepted(PromptStatus status) => status == PromptStatus.OK || status == PromptStatus.None;

        private static PromptResult Choose(Editor editor, string message, string defaultKeyword, string option)
        {
            var options = new PromptKeywordOptions(message) { AllowNone = true, AppendKeywordsToMessage = false };
            options.Keywords.Add(defaultKeyword);
            options.Keywords.Add(option);
            options.Keywords.Default = defaultKeyword;
            return editor.GetKeywords(options);
        }
    }
}
