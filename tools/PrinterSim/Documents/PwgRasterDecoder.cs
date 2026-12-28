using System.Buffers.Binary;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>
/// A strict decoder of PWG Raster (PWG 5102.4), to check what a client sends. It must not share any
/// code with an encoder: a mistake made by both would go unseen.
/// </summary>
public static class PwgRasterDecoder
{
    private const int HeaderLength = 1796, MaximumPage = 1 << 30;

    public static IReadOnlyList<RasterPage> Decode(ReadOnlyMemory<byte> document)
    {
        if (!document.Span.StartsWith("RaS2"u8)) throw new InvalidDocumentException("The synchronisation word is missing.");
        var pages = new List<RasterPage>();
        for (var position = 4; position < document.Length;) pages.Add(Page(document.Span, ref position));
        return pages.Count > 0 ? pages : throw new InvalidDocumentException("There is no page.");
    }

    private static RasterPage Page(ReadOnlySpan<byte> data, ref int position)
    {
        if (data.Length - position < HeaderLength || !data[position..].StartsWith("PwgRaster\0"u8))
            throw new InvalidDocumentException($"The page header at byte {position} is invalid.");
        var header = data.Slice(position, HeaderLength);
        position += HeaderLength;

        long width = Number(header, 372), height = Number(header, 376), bits = Number(header, 388), stride = Number(header, 392);
        if (width == 0 || height == 0 || bits is 0 or > 256 || stride != (width * bits + 7) / 8)
            throw new InvalidDocumentException("The dimensions do not agree.");
        if (stride > MaximumPage || height > MaximumPage / stride) throw new InvalidDocumentException("The page is too large.");

        var pixels = new byte[stride * height];
        for (var y = 0; y < height;)
        {
            var copies = Take(data, ref position, 1)[0] + 1;
            if (copies > height - y) throw new InvalidDocumentException("There are too many lines.");
            var line = pixels.AsSpan((int)(y * stride), (int)stride);
            Line(data, ref position, line, Math.Max(1, (int)bits / 8));
            for (var copy = 1; copy < copies; copy++) line.CopyTo(pixels.AsSpan((int)((y + copy) * stride)));
            y += copies;
        }
        return new((int)width, (int)height, (int)Number(header, 276), (int)Number(header, 280), (int)bits, (int)Number(header, 400), pixels);
    }

    private static void Line(ReadOnlySpan<byte> data, ref int position, Span<byte> line, int unit)
    {
        while (line.Length > 0)
        {
            var control = Take(data, ref position, 1)[0];
            if (control == 128) throw new InvalidDocumentException("Control byte 128 is reserved.");
            var isRun = control < 128;
            var length = (isRun ? control + 1 : 257 - control) * unit;
            if (length > line.Length) throw new InvalidDocumentException("A line is longer than announced.");
            var source = Take(data, ref position, isRun ? unit : length);
            for (var filled = 0; filled < length; filled += source.Length) source.CopyTo(line[filled..]);
            line = line[length..];
        }
    }

    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> data, ref int position, int length)
    {
        if (length > data.Length - position) throw new InvalidDocumentException("The data is truncated.");
        var taken = data.Slice(position, length);
        position += length;
        return taken;
    }

    private static uint Number(ReadOnlySpan<byte> header, int position) => BinaryPrimitives.ReadUInt32BigEndian(header[position..]);
}
