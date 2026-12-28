namespace PrinterApp.Raster;

/// <summary>Writes Apple Raster, image/urf.</summary>
/// <param name="output">Receives the compressed data, many lines at a time.</param>
/// <param name="totalPages">
/// Written once, at the start of the file. CUPS writes 0 when it is unknown, but some readers then find no page at all:
/// give the number whenever it is known.
/// </param>
public sealed class UrfWriter(Stream output, int totalPages = 0) : RasterWriter(output, totalPages, hasWhiteEnd: true)
{
    public void BeginPage(UrfPageHeader page)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.Check();
        Span<byte> bytes = stackalloc byte[UrfHeaderEncoding.FileLength + UrfHeaderEncoding.PageLength];
        bytes.Clear();
        UrfHeaderEncoding.WriteFile(TotalPages, bytes);
        UrfHeaderEncoding.WritePage(page, bytes[UrfHeaderEncoding.FileLength..]);
        OpenPage(page, PageCount == 0 ? bytes : bytes[UrfHeaderEncoding.FileLength..]);
    }
}
