using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Pixels;

/// <summary>Takes away the letters and the thin lines, and keeps what lies behind them with its edges sharp.</summary>
internal static class MedianFilter
{
    /// <summary>In pixels, on each side: about the height of the letters of a text.</summary>
    private const int Reach = 7;

    private const int Middle = (2 * Reach + 1) * (2 * Reach + 1) / 2;

    public static PixelImage Apply(PixelImage picture, CancellationToken cancellation)
    {
        var result = PixelImage.Create(picture.Width, picture.Height, picture.Format);
        Parallel.For(0, picture.Height, new() { CancellationToken = cancellation }, y =>
        {
            for (var part = 0; part < picture.BytesPerPixel; part++) FilterLine(picture, y, part, result.Line(y));
        });
        return result;
    }

    /// <summary>The window slides by one column at a time: only what enters and leaves is counted.</summary>
    private static void FilterLine(PixelImage picture, int y, int part, Span<byte> to)
    {
        Span<int> counts = stackalloc int[256];
        counts.Clear();
        var (median, below) = (0, 0);
        for (var x = -Reach; x <= Reach; x++) Count(x, 1, counts);
        for (var x = 0; x < picture.Width; x++)
        {
            if (x > 0)
            {
                Count(x - Reach - 1, -1, counts);
                Count(x + Reach, 1, counts);
            }
            while (below > Middle) below -= counts[--median];
            while (below + counts[median] <= Middle) below += counts[median++];
            to[x * picture.BytesPerPixel + part] = (byte)median;
        }

        void Count(int x, int by, Span<int> counts)
        {
            // Beyond the edge, the last pixel goes on.
            var at = Math.Clamp(x, 0, picture.Width - 1) * picture.BytesPerPixel + part;
            var pixels = picture.Pixels.Span;
            for (var dy = -Reach; dy <= Reach; dy++)
            {
                var value = pixels[Math.Clamp(y + dy, 0, picture.Height - 1) * picture.BytesPerLine + at];
                counts[value] += by;
                if (value < median) below += by;
            }
        }
    }
}
