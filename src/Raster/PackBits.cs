using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PrinterApp.Raster;

/// <summary>
/// The compression of PWG 5102.4, section 4.4: a count, then one pixel to repeat or several to copy. The standard
/// leaves the cutting free; this one gives the same bytes as CUPS, which wrote the official samples.
/// </summary>
internal static class PackBits
{
    private const int MaximumCount = 128;

    /// <summary>Enough for any line: at worst, each pixel has its own count.</summary>
    public static int MaximumLength(int width, int bytesPerPixel) => checked(width * (bytesPerPixel + 1));

    /// <returns>The number of bytes written.</returns>
    public static int Encode(ReadOnlySpan<byte> line, int bytesPerPixel, Span<byte> output) =>
        bytesPerPixel == 1 ? Encode(line, output) : Encode(MemoryMarshal.Cast<byte, Rgb>(line), output);

    private static int Encode<TPixel>(ReadOnlySpan<TPixel> line, Span<byte> output) where TPixel : unmanaged, IEquatable<TPixel>
    {
        var written = 0;
        while (!line.IsEmpty)
        {
            var repeated = CountRepeated(line);
            var isRun = repeated > 1 || line.Length == 1;
            var count = isRun ? repeated : CountDifferent(line);
            // A single pixel is a run of one, whatever follows it.
            output[written++] = (byte)(isRun || count == 1 ? count - 1 : 257 - count);
            var pixels = MemoryMarshal.AsBytes(line[..(isRun ? 1 : count)]);
            pixels.CopyTo(output[written..]);
            written += pixels.Length;
            line = line[count..];
        }
        return written;
    }

    private static int CountRepeated<TPixel>(ReadOnlySpan<TPixel> line) where TPixel : unmanaged, IEquatable<TPixel>
    {
        if (line.Length == 1 || !line[0].Equals(line[1])) return 1;
        var limited = MemoryMarshal.AsBytes(line[..Math.Min(line.Length, MaximumCount)]);
        // Equal to itself one pixel further: compared as bytes, many at a time.
        return 1 + limited.CommonPrefixLength(limited[Unsafe.SizeOf<TPixel>()..]) / Unsafe.SizeOf<TPixel>();
    }

    /// <summary>Stops before two equal pixels, which are better repeated.</summary>
    private static int CountDifferent<TPixel>(ReadOnlySpan<TPixel> line) where TPixel : unmanaged, IEquatable<TPixel>
    {
        var limit = Math.Min(line.Length - 1, MaximumCount);
        var count = 1;
        while (count < limit && !line[count].Equals(line[count + 1])) count++;
        // Nothing follows the last pixel of a line: it joins the others.
        return count == line.Length - 1 && count < MaximumCount ? count + 1 : count;
    }
}
