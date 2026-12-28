using System.Buffers.Binary;

namespace PrinterApp.Documents.Opening;

internal static class FileSignature
{
    /// <summary>Readers accept a PDF whose header comes after some foreign bytes, within this limit.</summary>
    private const int PdfHeaderZone = 1024;

    public static FileKind Read(Stream content)
    {
        var start = new byte[PdfHeaderZone];
        content.Position = 0;
        var length = content.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        return Of(start.AsSpan(0, length));
    }

    public static FileKind Of(ReadOnlySpan<byte> start) => start switch
    {
        [0xFF, 0xD8, 0xFF, ..] => FileKind.Jpeg,
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => FileKind.Png,
        [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'7' or (byte)'9', (byte)'a', ..] => FileKind.Gif,
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => FileKind.WebP,
        _ when IsBmp(start) => FileKind.Bmp,
        _ when start.IndexOf("%PDF-"u8) >= 0 => FileKind.Pdf,
        _ => FileKind.Unknown,
    };

    /// <summary>Two letters are not enough to tell a BMP from a text: the size of its second header is known.</summary>
    private static bool IsBmp(ReadOnlySpan<byte> start) =>
        start.Length >= 18 && start.StartsWith("BM"u8)
        && BinaryPrimitives.ReadUInt32LittleEndian(start[14..]) is 12 or 40 or 52 or 56 or 64 or 108 or 124;
}
