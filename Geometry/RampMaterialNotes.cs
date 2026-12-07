using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class RampMaterialNotes
    {
        public static void AddSection(DrawingModel drawing, IReadOnlyList<Point2> surface, double height,
            IReadOnlyList<RampRailingBay> sourceBays = null, RampParameters parameters = null, double sectionDimensionSpacing = 0)
        {
            // Stack leaders outside the railing, clear of the geometry and dimension strings.
            bool hasKerb = parameters == null || parameters.HasKerb;
            var bays = sourceBays ?? RampRailingGeometry.CreateBays(surface, hasKerb: hasKerb);
            RampRailingBay bay = bays.Last();
            Point2 middle = (bay.First + bay.Last) * .5;
            Point2 last = surface.Last();
            bool hasDimensionColumns = sectionDimensionSpacing > 0;
            double right = last.X + Math.Max(500, height * 9);
            double noteSpacing = height * (hasDimensionColumns ? 5 : 7);
            double high = last.Y + (hasDimensionColumns ? Math.Max(1050, 120 + 3 * noteSpacing) : 1050);
            void Note(Point2 target, double y, string text)
            {
                drawing.Leaders.Add(new LeaderPrimitive(target, new Point2(right, y),
                    new Point2(right + height * 2, y), text, height));
            }
            Point2 grip = last + new Point2(0, RampParameters.UpperHandrailHeight);
            if (hasDimensionColumns)
            {
                // Aim outside the extension dimension, on the actual upper quarter of the return.
                double radius = RampParameters.HandrailBendRadius + RampParameters.HandrailDiameter * .5;
                double dx = radius * .5;
                grip += new Point2(RampParameters.HandrailExtension + dx, Math.Sqrt(radius * radius - dx * dx) - radius);
            }
            Note(grip, high,
                "TAY VỊN INOX 304 Ø40×1.5\nHAI TẦNG 700/900; ĐẦU NỐI U, R100");
            Note(bay.Last + new Point2(0, 500), high - noteSpacing,
                "TRỤ TRÒN INOX 304 Ø50×2.0\nBƯỚC TIM ≤1200 mm");
            Note(middle + new Point2(0, bay.RailBottom(2) + RampParameters.InfillWidth * bay.ThicknessFactor * .5),
                high - 2 * noteSpacing, bay.RailCount + " THANH NGANG INOX 304 Ø20×1.5\nKHE ĐỨNG THỰC "
                    + bay.ClearOpening.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " mm");
            Note(bay.Last + new Point2(0, (hasKerb ? RampParameters.KerbHeight : 0) + RampParameters.BaseThickness), high - 3 * noteSpacing,
                "ĐẾ INOX 304 Ø70×8\n" + (hasKerb ? "ĐẶT TRÊN GỜ BTCT 150×100" : "ĐẶT TRÊN MẶT DỐC; CHẮN ĐÁY 30"));
            if (parameters != null)
            {
                double baseY = RampFloorAssembly.BaseTop(parameters,surface);
                double fillTop = RampFloorAssembly.AtDepth(surface,parameters.FinishBuildUp).Last().Y;
                void FloorNote(Point2 target, double y, string text)
                {
                    if (!hasDimensionColumns) { Note(target, y, text); return; }
                    // Reach the underside before the rise strings, and put the text beyond their outside column.
                    drawing.Leaders.Add(new LeaderPrimitive(target,
                        new Point2(last.X + sectionDimensionSpacing, y),
                        new Point2(Math.Max(right, last.X + 3 * sectionDimensionSpacing) + 2 * height, y), text, height));
                }
                FloorNote(new Point2(last.X-100,(baseY+fillTop)*.5),baseY+height*(hasDimensionColumns?-3:4),
                    "PHẦN TẠO DỐC DÀY BIẾN THIÊN\nVẬT LIỆU / LIÊN KẾT THEO HỒ SƠ THIẾT KẾ");
                FloorNote(new Point2(last.X-100,baseY-parameters.SlabThickness*.5),baseY-height*(hasDimensionColumns?7:5),
                    "SÀN NỀN BTCT NẰM NGANG, DÀY " + parameters.SlabThickness.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)
                    + "\nCỐT THÉP THEO HỒ SƠ KẾT CẤU");
            }
        }
    }
}
