namespace PrinterApp.Scanning;

public enum ScanFormat
{
    Jpeg,
    Png,
    Pdf,
}

internal static class ScanFormats
{
    /// <summary>From the best for the app to the worst.</summary>
    public static IReadOnlyList<ScanFormat> All { get; } = [ScanFormat.Jpeg, ScanFormat.Png, ScanFormat.Pdf];

    public static string MimeType(this ScanFormat format) => format switch
    {
        ScanFormat.Png => "image/png",
        ScanFormat.Pdf => "application/pdf",
        _ => "image/jpeg",
    };

    /// <summary>Looks at the first bytes: scanners do not always say what they send.</summary>
    /// <returns>Null when this is none of the formats the app asks for.</returns>
    public static ScanFormat? Recognize(ReadOnlySpan<byte> data) => data switch
    {
        [0xFF, 0xD8, 0xFF, ..] => ScanFormat.Jpeg,
        [0x89, (byte)'P', (byte)'N', (byte)'G', ..] => ScanFormat.Png,
        [(byte)'%', (byte)'P', (byte)'D', (byte)'F', ..] => ScanFormat.Pdf,
        _ => null,
    };

    /// <summary>Tells whether the file is whole. Scanners may add a few bytes after its end.</summary>
    public static bool HasEnd(this ScanFormat format, ReadOnlySpan<byte> data) => data[^Math.Min(data.Length, 1024)..].LastIndexOf(format switch
    {
        ScanFormat.Png => "IEND"u8,
        ScanFormat.Pdf => "%%EOF"u8,
        _ => [0xFF, 0xD9],
    }) >= 0;
}
