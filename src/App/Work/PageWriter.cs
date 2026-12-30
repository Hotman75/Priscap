using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Export;

namespace PrinterApp.App.Work;

/// <summary>Turns pages into the content of files: one for a PDF or a TIFF, one per page for other pictures.</summary>
/// <param name="words">What was read on each page. Null for a file that is not searchable.</param>
internal sealed class PageWriter(IOpenDocument pages, SaveOrder order, IReadOnlyList<IReadOnlyList<PageWord>>? words = null)
{
    private readonly bool _isPdf = order.Format is SaveFormat.Pdf or SaveFormat.SearchablePdf or SaveFormat.ArchivePdf;

    public string Extension => order.Format switch
    {
        _ when _isPdf => ".pdf",
        SaveFormat.Jpeg => ".jpg",
        SaveFormat.Tiff => ".tif",
        _ => ".png",
    };

    public int Files => _isPdf || order.Format == SaveFormat.Tiff ? 1 : pages.PageCount;

    /// <summary>False once a file could not be made as light as asked.</summary>
    public bool Fits { get; private set; } = true;

    public bool LosesPassword { get; private set; }

    public void Write(int file, Stream output, CancellationToken cancellationToken)
    {
        if (_isPdf)
        {
            var settings = new PdfExportSettings(HealthReport.Same<PdfQuality>(order.Quality), order.MaximumBytes) { Words = words, IsArchive = order.Format == SaveFormat.ArchivePdf };
            var result = PdfExporter.Write(pages, settings, output, cancellationToken);
            (Fits, LosesPassword) = (result.Fits, result.LosesPassword);
            return;
        }
        if (order.Format == SaveFormat.Tiff)
        {
            PictureExporter.WriteTiff(pages, output, cancellationToken);
            LosesPassword = Enumerable.Range(0, pages.PageCount).Any(pages.IsProtected);
            return;
        }
        if (order.Format == SaveFormat.Jpeg) PictureExporter.WriteJpeg(pages, file, output, cancellationToken);
        else PictureExporter.WritePng(pages, file, output, cancellationToken);
        LosesPassword |= pages.IsProtected(file);
    }
}
