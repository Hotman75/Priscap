namespace PrinterApp.PrinterSim.Imaging;

/// <summary>Takes a part of the test pattern at the resolution asked for, by averaging the pixels.</summary>
public static class PageScanner
{
    public static PixelImage Scan(int page, ScanArea area, int resolution, bool inColor)
    {
        var width = Scaled(area.Width);
        var height = Scaled(area.Height);
        var channels = inColor ? 3 : 1;
        var pixels = new byte[width * height * channels];
        Parallel.For(0, height, y =>
        {
            var line = pixels.AsSpan(y * width * channels, width * channels);
            var (top, bottom) = Source(y, height, area.Height);
            for (var x = 0; x < width; x++)
            {
                var (left, right) = Source(x, width, area.Width);
                var (r, g, b) = Average(page, area.X + left, area.X + right, area.Y + top, area.Y + bottom);
                if (inColor) (line[3 * x], line[3 * x + 1], line[3 * x + 2]) = (r, g, b);
                else line[x] = (byte)((299 * r + 587 * g + 114 * b + 500) / 1000);
            }
        });
        return new(width, height, channels, pixels);

        int Scaled(int length) => Math.Max(1, (int)Math.Round((double)length * resolution / TestPattern.DotsPerInch));
    }

    /// <returns>The pixels of the pattern under one pixel of the image: at least one.</returns>
    private static (int From, int To) Source(int index, int count, int length)
    {
        var from = (int)((long)index * length / count);
        return (from, Math.Max(from + 1, (int)((long)(index + 1) * length / count)));
    }

    private static (byte, byte, byte) Average(int page, int left, int right, int top, int bottom)
    {
        int red = 0, green = 0, blue = 0, count = (right - left) * (bottom - top);
        if (count == 1) return TestPattern.Pixel(page, left, top);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var (r, g, b) = TestPattern.Pixel(page, x, y);
                (red, green, blue) = (red + r, green + g, blue + b);
            }
        }
        return (Mean(red), Mean(green), Mean(blue));

        byte Mean(int sum) => (byte)((sum + count / 2) / count);
    }
}
