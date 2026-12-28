using System.Runtime.InteropServices;
using PrinterApp.Documents.Drawing;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Pdf;

/// <summary>Between the lines of a target and those PDFium draws on: blue, green, red, unused.</summary>
internal static class BandPixel
{
    public const int Size = 4;

    public static void Load(ReadOnlySpan<byte> target, Span<byte> band, PixelFormat format)
    {
        if (format == PixelFormat.Gray8)
        {
            var pixels = MemoryMarshal.Cast<byte, uint>(band);
            for (var x = 0; x < target.Length; x++) pixels[x] = target[x] * 0x01010101u;
            return;
        }
        for (int from = 0, to = 0; from < target.Length; from += 3, to += Size)
        {
            var pixel = band.Slice(to, Size);
            (pixel[0], pixel[1], pixel[2], pixel[3]) = (target[from + 2], target[from + 1], target[from], 255);
        }
    }

    public static void Store(ReadOnlySpan<byte> band, Span<byte> target, PixelFormat format)
    {
        if (format == PixelFormat.Gray8)
        {
            for (var x = 0; x < target.Length; x++)
            {
                var pixel = band.Slice(x * Size, Size);
                target[x] = Luminance.Of(pixel[2], pixel[1], pixel[0]);
            }
            return;
        }
        for (int from = 0, to = 0; to < target.Length; from += Size, to += 3)
            (target[to], target[to + 1], target[to + 2]) = (band[from + 2], band[from + 1], band[from]);
    }
}
