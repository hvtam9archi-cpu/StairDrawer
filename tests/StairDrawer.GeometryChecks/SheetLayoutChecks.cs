using System;
using StairDrawer.Geometry;
using StairDrawer.Models;

internal static class SheetLayoutChecks
{
    public static void Run()
    {
        Need(StairSheetLayout.MinimumScale(420 * 20, 297 * 20) == 20, "Exact A3 must fit at 1:20");
        Need(StairSheetLayout.MinimumScale(420 * 20 + 1, 100) == 25, "Width must round up to the next multiple of five");
        Need(StairSheetLayout.MinimumScale(100, 297 * 20 + 1) == 25, "Height must round up to the next multiple of five");
        Need(StairSheetLayout.MinimumScale(10, 10) == 5, "Small sections must support 1:5");
        Need(StairSheetLayout.MinimumScale(8400 + 1e-7, 100) == 20, "Scale estimation and fit must use the same tolerance");
        Need(!StairSheetLayout.Fits(6000, 7000, 20), "A portrait arrangement must not be rotated into landscape implicitly");
        Need(!StairSheetLayout.Fits(8401, 2000, 20), "Area alone is not enough: width must fit");
        Need(!StairSheetLayout.Fits(3000, 5941, 20), "Area alone is not enough: height must fit");

        // A source that fits at 1:20 needs 1:30 once its right-hand detail column is included.
        double sourceWidth = 7000, sourceHeight = 4000;
        int selected = 0;
        for (int scale = StairSheetLayout.MinimumScale(sourceWidth, sourceHeight); scale <= 100; scale += 5)
            if (StairSheetLayout.Fits(sourceWidth + 160 * scale, Math.Max(sourceHeight, 240 * scale), scale))
            { selected = scale; break; }
        Need(selected == 30, "Select the smallest sheet including the detail column and annotations");
        var options = new StairDetailOptions(100, 5, 10, "01", "CHI TIẾT BẬC THANG");
        Need(Math.Abs(options.Magnification - .5) < 1e-9, "A 1:10 detail must also work on a 1:5 sheet");
        Need(!StairSheetLayout.Fits(500000, 2000, 1000), "Oversized layouts must not pass at the maximum scale");
        Console.WriteLine("PASS: A3 landscape fit, scale increments, full composition and small-sheet detail ratios.");
    }

    private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
