using System.Buffers.Binary;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>An Exif segment with an orientation and a resolution, to put at the start of a JPEG.</summary>
internal static class ExifBlock
{
    private const int DirectoryLength = 2 + 4 * 12 + 4;

    public static byte[] AddTo(byte[] jpeg, int orientation, int dpi)
    {
        var tiff = new byte[8 + DirectoryLength + 8];
        "II*\0"u8.CopyTo(tiff);
        Write(4, 8);
        tiff[8] = 4;
        Entry(0, 0x0112, 3, orientation);
        Entry(1, 0x011A, 5, 8 + DirectoryLength);
        Entry(2, 0x011B, 5, 8 + DirectoryLength);
        Entry(3, 0x0128, 3, 2);
        Write(8 + DirectoryLength, dpi);
        Write(8 + DirectoryLength + 4, 1);
        return [0xFF, 0xD8, 0xFF, 0xE1, 0, (byte)(tiff.Length + 8), .. "Exif\0\0"u8, .. tiff, .. jpeg.AsSpan(2)];

        void Entry(int index, ushort tag, ushort type, int value)
        {
            var offset = 10 + index * 12;
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(offset), tag);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(offset + 2), type);
            Write(offset + 4, 1);
            Write(offset + 8, value);
        }

        void Write(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(offset), value);
    }
}
