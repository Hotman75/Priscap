using PrinterApp.Imaging;
using PrinterApp.TextEdit;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Sheets;

/// <summary>How much the lines of a sheet go down, in pixels per pixel to the right.</summary>
internal static class SheetLean
{
    private const int Width = 1000;

    /// <summary>In pixels, on each side, of what a pixel is compared with.</summary>
    private const int Reach = 10;

    /// <summary>A long strip would be enlarged for nothing.</summary>
    private const int MaximumHeight = 4000;

    public static double Find(PixelImage picture, CancellationToken cancellation)
    {
        var width = Math.Min(Width, picture.Width);
        var height = (int)Math.Round((double)picture.Height * width / picture.Width);
        if (height < 1 || height > MaximumHeight) return 0;
        var lines = KeepLines(ToGray(AreaResampler.Resize(picture, width, height, cancellation)));
        return PageLean.Find(lines, new(0, 0, width, height));
    }

    /// <summary>Only what is thin: a wide band of color has much more ink than the text, and tells much less.</summary>
    private static PixelImage KeepLines(PixelImage gray)
    {
        var sums = new long[(gray.Width + 1) * (gray.Height + 1)];
        for (var y = 0; y < gray.Height; y++)
        {
            var line = gray.Line(y);
            for (var (x, row) = (0, 0L); x < gray.Width; x++)
            {
                row += line[x];
                sums[(y + 1) * (gray.Width + 1) + x + 1] = sums[y * (gray.Width + 1) + x + 1] + row;
            }
        }
        var lines = PixelImage.Create(gray.Width, gray.Height, PixelFormat.Gray8);
        for (var y = 0; y < gray.Height; y++)
        {
            var from = gray.Line(y);
            var to = lines.Line(y);
            var (top, bottom) = (Math.Max(0, y - Reach) * (gray.Width + 1), Math.Min(gray.Height, y + Reach + 1) * (gray.Width + 1));
            for (var x = 0; x < gray.Width; x++)
            {
                var (left, right) = (Math.Max(0, x - Reach), Math.Min(gray.Width, x + Reach + 1));
                var around = (sums[bottom + right] - sums[bottom + left] - sums[top + right] + sums[top + left]) * (gray.Width + 1) / ((bottom - top) * (right - left));
                to[x] = around - from[x] > 40 ? byte.MinValue : byte.MaxValue;
            }
        }
        return lines;
    }

    private static PixelImage ToGray(PixelImage picture)
    {
        if (picture.Format == PixelFormat.Gray8) return picture;
        var gray = PixelImage.Create(picture.Width, picture.Height, PixelFormat.Gray8);
        var from = picture.Pixels.Span;
        var to = gray.Pixels.Span;
        for (var i = 0; i < to.Length; i++) to[i] = (byte)((from[i * 3] * 299 + from[i * 3 + 1] * 587 + from[i * 3 + 2] * 114) / 1000);
        return gray;
    }
}
