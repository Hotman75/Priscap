namespace PrinterApp.App.Phone;

/// <summary>The photos of recent phones. Their real kind counts, whatever their name says.</summary>
internal static class HeicPhoto
{
    private static readonly string[] Brands = ["heic", "heix", "heim", "heis", "hevc", "hevx", "mif1", "msf1", "avif"];

    public static bool IsAt(string path)
    {
        Span<byte> start = stackalloc byte[12];
        using var file = File.OpenRead(path);
        if (file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) < start.Length || !start[4..8].SequenceEqual("ftyp"u8)) return false;
        var brand = System.Text.Encoding.ASCII.GetString(start[8..]);
        return Brands.Contains(brand, StringComparer.Ordinal);
    }
}
