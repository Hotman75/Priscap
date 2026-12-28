namespace PrinterApp.Documents;

/// <summary>What a file may ask for. Beyond that it is refused before any memory is taken.</summary>
public static class DocumentLimits
{
    /// <summary>What an image may announce: the largest phone sensors give 200 million.</summary>
    public const long AnnouncedPixels = 250_000_000;

    /// <summary>
    /// What is held in memory, 4 bytes each. An A4 page at 600 dpi has 35 million pixels: a larger JPEG is
    /// decoded at a half, a quarter or an eighth of its size, other formats are refused.
    /// </summary>
    public const long DecodedPixels = 100_000_000;

    /// <summary>The longest side of a page, in points: about 350 meters.</summary>
    public const double PageSide = 1_000_000;

    /// <summary>PDFium counts the bytes of a file on 32 bits.</summary>
    public const long PdfBytes = uint.MaxValue;
}
