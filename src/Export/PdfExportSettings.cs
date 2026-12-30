using PrinterApp.Documents;

namespace PrinterApp.Export;

/// <param name="MaximumBytes">The quality then goes down, page by page, as far as needed to fit.</param>
public sealed record PdfExportSettings(PdfQuality Quality = PdfQuality.Original, long? MaximumBytes = null)
{
    /// <summary>The file is held in memory until it is known to fit.</summary>
    public const long HighestMaximum = 1L << 30;

    /// <summary>What was read on each page of the document, to make its text searchable. A page that keeps its own text does not need it. Null when nothing was read.</summary>
    public IReadOnlyList<IReadOnlyList<PageWord>>? Words { get; init; }
}
