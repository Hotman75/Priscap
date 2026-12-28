using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Export;

namespace PrinterApp.App.Work;

/// <summary>Turns pages into the content of files: one for a PDF, one per page for pictures.</summary>
internal sealed class PageWriter(IOpenDocument pages, SaveOrder order)
{
    public string Extension => order.Format switch
    {
        SaveFormat.Pdf => ".pdf",
        SaveFormat.Jpeg => ".jpg",
        _ => ".png",
    };

    public int Files => order.Format == SaveFormat.Pdf ? 1 : pages.PageCount;

    /// <summary>False once a file could not be made as light as asked.</summary>
    public bool Fits { get; private set; } = true;

    public bool LosesPassword { get; private set; }

    public void Write(int file, Stream output, CancellationToken cancellationToken)
    {
        if (order.Format == SaveFormat.Pdf)
        {
            var result = PdfExporter.Write(pages, new(HealthReport.Same<PdfQuality>(order.Quality), order.MaximumBytes), output, cancellationToken);
            (Fits, LosesPassword) = (result.Fits, result.LosesPassword);
            return;
        }
        if (order.Format == SaveFormat.Jpeg) PictureExporter.WriteJpeg(pages, file, output, cancellationToken);
        else PictureExporter.WritePng(pages, file, output, cancellationToken);
        LosesPassword |= pages.IsProtected(file);
    }
}
