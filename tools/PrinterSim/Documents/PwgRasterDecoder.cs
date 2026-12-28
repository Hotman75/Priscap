using System.Buffers.Binary;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>
/// A strict decoder of PWG Raster (PWG 5102.4), to check what a client sends. It must not share any
/// code with an encoder: a mistake made by both would go unseen.
/// </summary>
public static class PwgRasterDecoder
{
    private const int HeaderLength = 1796;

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

        var pixels = PageUnpacker.Unpack(data, ref position, stride, height, Math.Max(1, (int)bits / 8), lineEnd: null);
        return new((int)width, (int)height, (int)Number(header, 276), (int)Number(header, 280), (int)bits, (int)Number(header, 400), pixels);
    }

    private static uint Number(ReadOnlySpan<byte> header, int position) => BinaryPrimitives.ReadUInt32BigEndian(header[position..]);
}
