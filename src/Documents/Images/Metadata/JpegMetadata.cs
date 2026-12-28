using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

internal static class JpegMetadata
{
    private const byte StartOfScan = 0xDA;
    private const byte App0 = 0xE0;
    private const byte App1 = 0xE1;

    /// <summary>Exif first: many cameras leave a fixed value in the JFIF header.</summary>
    public static ImageResolution? ReadResolution(Stream content)
    {
        ImageResolution? jfif = null;
        long position = 2;
        for (var i = 0; i < BlockReader.MaximumBlocks; i++)
        {
            if (BlockReader.ReadAt(content, position, 4) is not [0xFF, var marker, ..] header || marker == StartOfScan) break;
            if (marker == 0xFF)
            {
                position++;
                continue;
            }
            var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) - 2;
            if (length < 0) break;
            if (marker is App0 or App1 && BlockReader.ReadAt(content, position + 4, length) is { } segment)
            {
                if (marker == App1 && segment.AsSpan().StartsWith("Exif\0\0"u8) && ExifResolution.Read(segment.AsSpan(6)) is { } exif) return exif;
                if (marker == App0 && segment.AsSpan().StartsWith("JFIF\0"u8)) jfif ??= ReadJfif(segment);
            }
            position += 4 + length;
        }
        return jfif;
    }

    private static ImageResolution? ReadJfif(ReadOnlySpan<byte> segment)
    {
        if (segment.Length < 12) return null;
        var (x, y) = (BinaryPrimitives.ReadUInt16BigEndian(segment[8..]), BinaryPrimitives.ReadUInt16BigEndian(segment[10..]));
        return segment[7] switch
        {
            1 => new(x, y),
            2 => ImageResolution.PerMeter(x * 100.0, y * 100.0),
            _ => null,
        };
    }
}
