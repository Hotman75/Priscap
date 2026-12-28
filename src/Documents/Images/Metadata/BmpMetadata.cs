using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

internal static class BmpMetadata
{
    /// <summary>Older headers have no resolution.</summary>
    private const int FirstHeaderWithResolution = 40;

    public static ImageResolution? ReadResolution(Stream content)
    {
        if (BlockReader.ReadAt(content, 14, 32) is not { } header) return null;
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) < FirstHeaderWithResolution) return null;
        return ImageResolution.PerMeter(BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(24)), BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(28)));
    }
}
