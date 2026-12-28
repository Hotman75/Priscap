using System.Buffers.Binary;

namespace PrinterApp.Imaging;

/// <summary>The library writes no resolution: its JFIF header says "1 by 1, without unit". This puts the real one in.</summary>
internal static class JpegResolution
{
    private const int UnitPosition = 13, HorizontalPosition = 14, VerticalPosition = 16, HeadLength = 18;
    private const byte PixelsPerInch = 1;

    /// <summary>The start of the file, then the JFIF block, which has a fixed length and always comes first.</summary>
    private static ReadOnlySpan<byte> Start => [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0];

    public static void Write(ReadOnlySpan<byte> jpeg, ushort resolution, Stream output)
    {
        if (jpeg.Length < HeadLength || !jpeg.StartsWith(Start)) throw new InvalidOperationException("The JPEG encoder wrote no JFIF header.");
        Span<byte> head = stackalloc byte[HeadLength];
        jpeg[..HeadLength].CopyTo(head);
        head[UnitPosition] = PixelsPerInch;
        BinaryPrimitives.WriteUInt16BigEndian(head[HorizontalPosition..], resolution);
        BinaryPrimitives.WriteUInt16BigEndian(head[VerticalPosition..], resolution);
        output.Write(head);
        output.Write(jpeg[HeadLength..]);
    }
}
