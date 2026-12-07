using System;

namespace StairDrawer.Models
{
    internal enum RampLayoutType { LShape, UShape, UserPath, Straight }
    internal enum RampDrawingMode { Plan, Section, RailingDetail, FloorDetail }
    internal enum RampFloorFinish { TexturedMortar, RoughStone }

    internal sealed class RampParameters
    {
        public RampParameters(RampLayoutType layoutType, double rise = 600, double slopeDenominator = 12,
            double clearWidth = 1500, double landingLength = 1500, double flightGap = 200,
            double slabThickness = 150, bool drawHandrails = true, bool hasKerb = true,
            RampFloorFinish floorFinish = RampFloorFinish.TexturedMortar)
        {
            if (!Enum.IsDefined(typeof(RampLayoutType), layoutType)) throw new ArgumentOutOfRangeException(nameof(layoutType));
            if (!Enum.IsDefined(typeof(RampFloorFinish), floorFinish)) throw new ArgumentOutOfRangeException(nameof(floorFinish));
            Check(rise, 10, 10000, "Chênh cao phải từ 10 đến 10000 mm.");
            if (!NumericValidation.IsFinite(slopeDenominator) || Math.Abs(slopeDenominator - FixedSlopeDenominator) > 1e-9)
                throw new ArgumentException("Ramp sử dụng độ dốc cố định 1:12.");
            Check(clearWidth, 1200, 10000, "Bề rộng thông thủy phải từ 1200 đến 10000 mm.");
            Check(landingLength, Math.Max(1400, clearWidth), 20000,
                "Chiếu nghỉ phải từ 1400 đến 20000 mm và không nhỏ hơn bề rộng dốc.");
            Check(flightGap, 0, 10000, "Khe thông thủy giữa hai bản dốc phải từ 0 đến 10000 mm.");
            if (layoutType == RampLayoutType.UShape && flightGap < landingLength - clearWidth)
                throw new ArgumentException("Tăng khe thông thủy giữa hai vế để hai chiếu đầu/cuối không chồng nhau (ít nhất chiều dài chiếu nghỉ − bề rộng).");
            Check(slabThickness, 80, 500, "Chiều dày sàn nền ngang phải từ 80 đến 500 mm.");
            if (!drawHandrails) throw new ArgumentException("Ramp tiếp cận phải có lan can, tay vịn liên tục hai bên theo mục 2.2.4.");
            if (rise * slopeDenominator > 300000)
                throw new ArgumentException("Tổng chiều dài phần dốc vượt 300000 mm; giảm chênh cao hoặc mẫu số độ dốc.");
            LayoutType = layoutType; Rise = rise; SlopeDenominator = FixedSlopeDenominator;
            ClearWidth = clearWidth; LandingLength = landingLength; FlightGap = flightGap;
            SlabThickness = slabThickness; DrawHandrails = drawHandrails;
            HasKerb = hasKerb;
            FloorFinish = floorFinish;
        }

        public RampLayoutType LayoutType { get; }
        public double Rise { get; }
        public double SlopeDenominator { get; }
        public double ClearWidth { get; }
        public double LandingLength { get; }
        public double FlightGap { get; }
        public double SlabThickness { get; }
        public bool DrawHandrails { get; }
        public bool HasKerb { get; }
        public RampFloorFinish FloorFinish { get; }
        public double FinishThickness => 20;
        public double BeddingThickness => FloorFinish == RampFloorFinish.RoughStone ? 20 : 0;
        public double FinishBuildUp => FinishThickness + BeddingThickness;
        // Depth below the lower walking datum; the raised end also includes the variable-depth slope fill.
        public double TotalFloorThickness => FinishBuildUp + SlabThickness;
        public double SupportHeight => HasKerb ? KerbHeight : 0;
        public double SideMargin => HasKerb ? KerbWidth : EdgeMargin;
        public double PostPlaneOffset => HasKerb ? KerbWidth * .5 : GuardPlaneOffset;
        public double FlightPitch => ClearWidth + 2 * SideMargin + FlightGap;
        public int InfillCount => HasKerb ? HorizontalRailCount : HorizontalRailCount + 1;
        public RampParameters WithRise(double rise) => new RampParameters(LayoutType, rise, FixedSlopeDenominator,
            ClearWidth, LandingLength, FlightGap, SlabThickness, true, HasKerb, FloorFinish);
        public const double FixedSlopeDenominator = 12;
        public const double MaximumFlightRun = 9000;
        // Drawing convention for V-shaped anti-slip grooves; not a groove construction specification.
        public const double GrooveMarkPitch = 150;
        public const double UpperHandrailHeight = 900;
        public const double LowerHandrailHeight = 700;
        public const double HandrailExtension = 300;
        public const double HandrailBendRadius = (UpperHandrailHeight - LowerHandrailHeight) * .5;
        public const double KerbHeight = 100;
        public const double MinimumKerbHeight = 50;
        // Selected round stainless tube sizes, not dimensions prescribed by QCVN 10.
        public const double HandrailDiameter = 40;
        public const double HandrailThickness = 1.5;
        public const double WallClearance = 40;
        // Selected structural width: 70 mm foot cover + 40 mm bearing allowance on each side.
        public const double KerbWidth = 150;
        public const double EdgeMargin = 100;
        public const double PostWidth = 50;
        public const double PostThickness = 2;
        public const double BaseDiameter = 70;
        public const double BaseThickness = 8;
        public const double MaximumPostSpacing = 1200; // Horizontal center-to-center distance in the developed section.
        // Six horizontal round infill tubes replace the previous vertical pickets.
        public const double InfillWidth = 20;
        public const double InfillThickness = 1.5;
        public const int HorizontalRailCount = 6;
        public const double MaximumInfillOpening = 99;
        public const double GuardPlaneOffset = 65;
        public const double LowGuardBottom = 30;

        private static void Check(double value, double minimum, double maximum, string message)
        {
            if (!NumericValidation.IsFinite(value) || value < minimum || value > maximum)
                throw new ArgumentException(message);
        }
    }
}
