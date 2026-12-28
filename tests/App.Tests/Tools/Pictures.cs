using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.App.Tests.Tools;

/// <summary>Compares pictures of different sizes, as an eye would from some distance.</summary>
internal static class Pictures
{
    private const int Columns = 60, Rows = 85, PointsPerInch = 72;

    public static PixelImage Read(Stream jpeg, int dotsPerInch)
    {
        using var document = DocumentOpener.Open(jpeg);
        var size = document.GetPageSize(0);
        var scale = (float)dotsPerInch / PointsPerInch;
        var image = PixelImage.Create((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale), PixelFormat.Rgb24);
        document.DrawPage(0, image, Matrix3x2.CreateScale(scale), new(0, 0, image.Width, image.Height));
        return image;
    }

    public static PixelImage Read(RasterPage page)
    {
        Assert.Equal(8, page.BitsPerPixel / (page.ColorSpace == 18 ? 1 : 3));
        return new(page.Width, page.Height, page.ColorSpace == 18 ? PixelFormat.Gray8 : PixelFormat.Rgb24, page.Pixels.ToArray());
    }

    /// <returns>The largest difference between the same places of both, from 0 to 255.</returns>
    public static double LargestDifference(PixelImage one, PixelImage other) =>
        Averages(one).Zip(Averages(other), (a, b) => (double)Vector3.Abs(a - b).Length()).Max();

    private static IEnumerable<Vector3> Averages(PixelImage image)
    {
        for (var row = 0; row < Rows; row++)
            for (var column = 0; column < Columns; column++)
                yield return Average(image, column, row);
    }

    private static Vector3 Average(PixelImage image, int column, int row)
    {
        var (left, right) = (image.Width * column / Columns, image.Width * (column + 1) / Columns);
        var (top, bottom) = (image.Height * row / Rows, image.Height * (row + 1) / Rows);
        var sum = Vector3.Zero;
        for (var y = top; y < bottom; y++)
        {
            var line = image.Line(y);
            for (var x = left; x < right; x++)
            {
                sum += image.Format == PixelFormat.Gray8 ? new(line[x]) : new(line[x * 3], line[(x * 3) + 1], line[(x * 3) + 2]);
            }
        }
        return sum / ((right - left) * (bottom - top));
    }
}
