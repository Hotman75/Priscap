using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Pixels;

/// <summary>Reads a picture between its pixels, to draw it at another size.</summary>
internal static class PixelMix
{
    /// <summary>The four pixels around that place, each as much as it is close.</summary>
    public static void Read(PixelImage from, double x, double y, Span<byte> to)
    {
        var (left, top) = (Math.Min((int)x, from.Width - 1), Math.Min((int)y, from.Height - 1));
        var (across, down) = (x - (int)x, y - (int)y);
        var upper = from.Line(top);
        var lower = from.Line(Math.Min(top + 1, from.Height - 1));
        var (first, second) = (left * 3, Math.Min(left + 1, from.Width - 1) * 3);
        for (var i = 0; i < 3; i++)
            to[i] = (byte)Math.Round((upper[first + i] * (1 - across) + upper[second + i] * across) * (1 - down) + (lower[first + i] * (1 - across) + lower[second + i] * across) * down);
    }
}
