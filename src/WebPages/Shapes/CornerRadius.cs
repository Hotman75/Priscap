using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Measures how round the corners of a shape are.</summary>
internal static class CornerRadius
{
    /// <summary>In half pixels of the sheet, from the corner.</summary>
    private const int Steps = 30;

    /// <summary>Goes from each corner to the middle, and counts what is missing before the edge.</summary>
    /// <param name="box">In CSS pixels.</param>
    /// <returns>In CSS pixels. Zero for square corners.</returns>
    public static double Measure(PixelImage picture, double scale, Box box, Func<Shade, bool> isShape)
    {
        var (right, bottom) = (box.Right - 1, box.Bottom - 1);
        var missing = Figures.Median([Missing(box.X, box.Y, 1, 1), Missing(right, box.Y, -1, 1), Missing(box.X, bottom, 1, -1), Missing(right, bottom, -1, -1)]);
        // A round corner misses its square by (√2 - 1) / √2 of its radius on each side.
        var radius = (missing - 0.6) * 3.41;
        return radius < 2.5 ? 0 : Math.Min(Math.Round(radius), Math.Floor(Math.Min(box.Width, box.Height) / 2));

        double Missing(double x, double y, int dx, int dy)
        {
            var step = 0;
            while (step < Steps - 1 && !isShape(picture.Near((x + dx * step / 2.0) * scale, (y + dy * step / 2.0) * scale))) step++;
            return step / 2.0;
        }
    }
}
