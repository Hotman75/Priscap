namespace PrinterApp.Raster;

/// <summary>Writes PWG Raster (PWG 5102.4), image/pwg-raster.</summary>
/// <param name="output">Receives the compressed data, many lines at a time.</param>
/// <param name="totalPages">Written in each page header; 0 if it is unknown.</param>
public sealed class PwgRasterWriter(Stream output, int totalPages = 0) : RasterWriter(output, totalPages, hasWhiteEnd: false)
{
    private static ReadOnlySpan<byte> Synchronisation => "RaS2"u8;

    public void BeginPage(PwgPageHeader page)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.Check();
        Span<byte> bytes = stackalloc byte[Synchronisation.Length + PwgHeaderEncoding.Length];
        bytes.Clear();
        Synchronisation.CopyTo(bytes);
        PwgHeaderEncoding.Write(page, TotalPages, bytes[Synchronisation.Length..]);
        OpenPage(page, PageCount == 0 ? bytes : bytes[Synchronisation.Length..]);
    }
}
