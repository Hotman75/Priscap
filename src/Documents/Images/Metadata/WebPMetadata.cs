using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

internal static class WebPMetadata
{
    /// <summary>From the EXIF chunk, usually placed after the pixels.</summary>
    public static ImageResolution? ReadResolution(Stream content)
    {
        long position = 12;
        for (var i = 0; i < BlockReader.MaximumBlocks; i++)
        {
            if (BlockReader.ReadAt(content, position, 8) is not { } header) return null;
            var length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
            if (header.AsSpan(0, 4).SequenceEqual("EXIF"u8))
            {
                if (BlockReader.ReadAt(content, position + 8, (int)Math.Min(length, BlockReader.MaximumLength)) is not { } data) return null;
                // Some writers keep the prefix that JPEG requires.
                return ExifResolution.Read(data.AsSpan().StartsWith("Exif\0\0"u8) ? data.AsSpan(6) : data);
            }
            position += 8 + length + (length & 1);
        }
        return null;
    }
}
