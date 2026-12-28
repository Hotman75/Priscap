namespace PrinterApp.PrinterSim.Documents;

/// <summary>The formats the simulator recognises by their first bytes.</summary>
internal static class DocumentFormats
{
    public const string PwgRaster = "image/pwg-raster", Jpeg = "image/jpeg", AppleRaster = "image/urf", Pdf = "application/pdf";

    private static readonly (string Format, string Extension, byte[] Signature)[] Known =
    [
        (PwgRaster, "pwg", [.. "RaS2"u8]),
        (Jpeg, "jpg", [0xFF, 0xD8, 0xFF]),
        (AppleRaster, "urf", [.. "UNIRAST\0"u8]),
        (Pdf, "pdf", [.. "%PDF-"u8]),
    ];

    public static string? Recognize(ReadOnlySpan<byte> data)
    {
        foreach (var known in Known)
        {
            if (data.StartsWith(known.Signature)) return known.Format;
        }
        return null;
    }

    public static bool IsKnown(string format) => Known.Any(k => k.Format == format);

    public static string Extension(string? format) => Known.FirstOrDefault(k => k.Format == format).Extension ?? "bin";
}
