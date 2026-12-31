namespace PrinterApp.App.Documents;

/// <summary>The pictures that only the system can read. Their real kind counts, whatever their name says.</summary>
internal enum SystemPicture
{
    None,

    /// <summary>The photos of recent phones.</summary>
    Heic,

    /// <summary>What scanners and faxes write, often with several pages.</summary>
    Tiff,
}

internal static class SystemPictures
{
    private static readonly string[] HeicBrands = ["heic", "heix", "heim", "heis", "hevc", "hevx", "mif1", "msf1", "avif"];

    public static SystemPicture KindOf(string path)
    {
        Span<byte> start = stackalloc byte[12];
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) < start.Length) return SystemPicture.None;
        // The usual kind, then the one for files above 4 GB, in both orders of bytes.
        if (start[..4] is [(byte)'I', (byte)'I', 42 or 43, 0] or [(byte)'M', (byte)'M', 0, 42 or 43]) return SystemPicture.Tiff;
        var brand = System.Text.Encoding.ASCII.GetString(start[8..]);
        return start[4..8].SequenceEqual("ftyp"u8) && HeicBrands.Contains(brand, StringComparer.Ordinal) ? SystemPicture.Heic : SystemPicture.None;
    }
}
