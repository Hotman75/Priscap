namespace PrinterApp.Export;

/// <param name="MaximumBytes">The quality then goes down, page by page, as far as needed to fit.</param>
public sealed record PdfExportSettings(PdfQuality Quality = PdfQuality.Original, long? MaximumBytes = null)
{
    /// <summary>The file is held in memory until it is known to fit.</summary>
    public const long HighestMaximum = 1L << 30;
}
