using PrinterApp.Documents.Pdf.Writing;

namespace PrinterApp.Export;

/// <summary>A page as it would be written.</summary>
/// <param name="Bytes">What it adds to the file, more or less.</param>
internal sealed record PlannedPage(PdfPage Page, long Bytes)
{
    public bool IsDrawn { get; init; }
}
