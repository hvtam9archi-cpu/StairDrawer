using System;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    internal static class StairSheetLayout
    {
        public const double PaperWidth = 420;
        public const double PaperHeight = 297;
        public const int ScaleStep = 5;
        public const int MaximumScale = 1000;
        private const double Tolerance = 1e-6;

        public static int MinimumScale(double width, double height)
        {
            ValidateSize(width, height);
            double required = Math.Max(Math.Max(0, width - Tolerance) / PaperWidth,
                Math.Max(0, height - Tolerance) / PaperHeight);
            if (required > MaximumScale)
                throw new ArgumentException("Bố cục vượt khung A3 ngang ở tỷ lệ 1:1000.");
            // Test this candidate and every subsequent multiple of five against the full layout.
            return (int)Math.Max(ScaleStep, Math.Ceiling(required / ScaleStep) * ScaleStep);
        }

        public static bool Fits(double width, double height, int scale)
        {
            ValidateSize(width, height);
            if (scale < ScaleStep || scale > MaximumScale || scale % ScaleStep != 0)
                throw new ArgumentOutOfRangeException(nameof(scale));
            return width <= PaperWidth * scale + Tolerance && height <= PaperHeight * scale + Tolerance;
        }

        private static void ValidateSize(double width, double height)
        {
            if (!NumericValidation.IsFinite(width) || width < 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            if (!NumericValidation.IsFinite(height) || height < 0)
                throw new ArgumentOutOfRangeException(nameof(height));
        }
    }
}
