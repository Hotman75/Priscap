using System.Buffers.Binary;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>
/// A strict decoder of Apple Raster (image/urf), to check what a client sends. The format has no public specification:
/// this follows what CUPS reads. It must not share any code with an encoder: a mistake made by both would go unseen.
/// </summary>
public static class UrfDecoder
{
    private const int FileHeaderLength = 12, PageHeaderLength = 32, HighestSides = 3;
    private const byte White = 0xFF;

    public static IReadOnlyList<RasterPage> Decode(ReadOnlyMemory<byte> document)
    {
        var data = document.Span;
        if (data.Length < FileHeaderLength || !data.StartsWith("UNIRAST\0"u8)) throw new InvalidDocumentException("The file header is invalid.");
        var announced = Number(data, 8); // 0 if the client did not know
        var pages = new List<RasterPage>();
        for (var position = FileHeaderLength; position < data.Length;) pages.Add(Page(data, ref position));
        if (pages.Count == 0) throw new InvalidDocumentException("There is no page.");
        if (announced != 0 && announced != pages.Count)
            throw new InvalidDocumentException($"{announced} pages are announced, but there are {pages.Count}.");
        return pages;
    }

    private static RasterPage Page(ReadOnlySpan<byte> data, ref int position)
    {
        if (data.Length - position < PageHeaderLength) throw new InvalidDocumentException($"The page header at byte {position} is truncated.");
        var header = data.Slice(position, PageHeaderLength);
        position += PageHeaderLength;

        int bits = header[0], sides = header[2], quality = header[3];
        var colorSpace = PwgColorSpace(header[1], bits);
        if (sides > HighestSides) throw new InvalidDocumentException($"Unknown sides {sides}.");
        if (quality is not (0 or 3 or 4 or 5)) throw new InvalidDocumentException($"Unknown quality {quality}.");
        long width = Number(header, 12), height = Number(header, 16), resolution = Number(header, 20);
        if (width == 0 || height == 0) throw new InvalidDocumentException("The page is empty.");
        if (resolution is 0 or > ushort.MaxValue) throw new InvalidDocumentException($"Impossible resolution {resolution}.");

        var pixels = PageUnpacker.Unpack(data, ref position, width * bits / 8, height, bits / 8, White);
        return new((int)width, (int)height, (int)resolution, (int)resolution, bits, colorSpace, pixels);
    }

    /// <summary>The numbers of the two formats differ: 0 is gray here, and 18 in PWG Raster.</summary>
    private static int PwgColorSpace(byte colorSpace, int bits) => (colorSpace, bits) switch
    {
        (0, 8 or 16) => 18, // sGray
        (1, 24 or 48) => 19, // sRGB
        (3, 24 or 48) => 20, // Adobe RGB
        (5, 24 or 48) => 1, // device RGB
        _ => throw new InvalidDocumentException($"Unknown color space {colorSpace} with {bits} bits per pixel."),
    };

    private static uint Number(ReadOnlySpan<byte> data, int position) => BinaryPrimitives.ReadUInt32BigEndian(data[position..]);
}
