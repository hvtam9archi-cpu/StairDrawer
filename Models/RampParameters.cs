using System;

namespace StairDrawer.Models
{
    internal enum RampLayoutType { LShape, UShape, UserPath, Straight }

    internal sealed class RampParameters
    {
        public RampParameters(RampLayoutType layoutType, double rise = 600, double slopeDenominator = 12,
            double clearWidth = 1500, double landingLength = 1500, double flightGap = 200,
            double slabThickness = 150, bool drawHandrails = true)
        {
            if (!Enum.IsDefined(typeof(RampLayoutType), layoutType)) throw new ArgumentOutOfRangeException(nameof(layoutType));
            Check(rise, 10, 10000, "Chênh cao phải từ 10 đến 10000 mm.");
            Check(slopeDenominator, 12, 100, "Độ dốc 1:N: N phải từ 12 đến 100.");
            Check(clearWidth, 1200, 10000, "Bề rộng thông thủy phải từ 1200 đến 10000 mm.");
            Check(landingLength, Math.Max(1400, clearWidth), 20000,
                "Chiếu nghỉ phải từ 1400 đến 20000 mm và không nhỏ hơn bề rộng dốc.");
            Check(flightGap, 200, 10000, "Khe giữa hai vế phải từ 200 đến 10000 mm.");
            if (layoutType == RampLayoutType.UShape && flightGap < landingLength - clearWidth + 200)
                throw new ArgumentException("Tăng khe giữa hai vế để hai chiếu đầu/cuối không chồng nhau (ít nhất chiều dài chiếu nghỉ − bề rộng + 200 mm).");
            Check(slabThickness, 80, 500, "Chiều dày bản dốc phải từ 80 đến 500 mm.");
            if (rise * slopeDenominator > 300000)
                throw new ArgumentException("Tổng chiều dài phần dốc vượt 300000 mm; giảm chênh cao hoặc mẫu số độ dốc.");
            LayoutType = layoutType; Rise = rise; SlopeDenominator = slopeDenominator;
            ClearWidth = clearWidth; LandingLength = landingLength; FlightGap = flightGap;
            SlabThickness = slabThickness; DrawHandrails = drawHandrails;
        }

        public RampLayoutType LayoutType { get; }
        public double Rise { get; }
        public double SlopeDenominator { get; }
        public double ClearWidth { get; }
        public double LandingLength { get; }
        public double FlightGap { get; }
        public double SlabThickness { get; }
        public bool DrawHandrails { get; }
        public const double MaximumFlightRun = 9000;
        public const double UpperHandrailHeight = 900;
        public const double LowerHandrailHeight = 700;
        public const double HandrailExtension = 300;
        public const double KerbHeight = 100;

        private static void Check(double value, double minimum, double maximum, string message)
        {
            if (!NumericValidation.IsFinite(value) || value < minimum || value > maximum)
                throw new ArgumentException(message);
        }
    }
}
