using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

internal static class PngMetadata
{
    private const int Meter = 1;

    /// <summary>From the pHYs chunk, always placed before the pixels.</summary>
    public static ImageResolution? ReadResolution(Stream content)
    {
        long position = 8;
        for (var i = 0; i < BlockReader.MaximumBlocks; i++)
        {
            if (BlockReader.ReadAt(content, position, 8) is not { } header) return null;
            var kind = header.AsSpan(4);
            if (kind.SequenceEqual("IDAT"u8)) return null;
            if (kind.SequenceEqual("pHYs"u8))
            {
                return BlockReader.ReadAt(content, position + 8, 9) is { } data && data[8] == Meter
                    ? ImageResolution.PerMeter(BinaryPrimitives.ReadUInt32BigEndian(data), BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4)))
                    : null;
            }
            position += 12L + BinaryPrimitives.ReadUInt32BigEndian(header);
        }
        return null;
    }
}
