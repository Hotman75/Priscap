using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

/// <summary>The resolution in the first directory of an Exif block, which is laid out as a TIFF file.</summary>
internal static class ExifResolution
{
    private const ushort TagX = 0x011A;
    private const ushort TagY = 0x011B;
    private const ushort TagUnit = 0x0128;
    private const ushort Centimeter = 3;
    private const int EntryLength = 12;

    public static ImageResolution? Read(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8) return null;
        bool little;
        if (tiff.StartsWith("II"u8)) little = true;
        else if (tiff.StartsWith("MM"u8)) little = false;
        else return null;

        var directory = Int32(tiff, 4, little);
        if (directory > tiff.Length - 2) return null;
        var entries = tiff[((int)directory + 2)..];
        var count = Math.Min(Int16(tiff, (int)directory, little), entries.Length / EntryLength);
        double x = 0, y = 0, scale = 1;
        for (var i = 0; i < count; i++)
        {
            var entry = entries.Slice(i * EntryLength, EntryLength);
            switch (Int16(entry, 0, little))
            {
                case TagX: x = Ratio(tiff, Int32(entry, 8, little), little); break;
                case TagY: y = Ratio(tiff, Int32(entry, 8, little), little); break;
                case TagUnit when Int16(entry, 8, little) == Centimeter: scale = 2.54; break;
            }
        }
        return x > 0 && y > 0 ? new(x * scale, y * scale) : null;
    }

    private static double Ratio(ReadOnlySpan<byte> tiff, uint offset, bool little)
    {
        if (offset > tiff.Length - 8) return 0;
        var divisor = Int32(tiff, (int)offset + 4, little);
        return divisor == 0 ? 0 : (double)Int32(tiff, (int)offset, little) / divisor;
    }

    private static ushort Int16(ReadOnlySpan<byte> bytes, int offset, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]) : BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);

    private static uint Int32(ReadOnlySpan<byte> bytes, int offset, bool little) =>
        little ? BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]) : BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
}
