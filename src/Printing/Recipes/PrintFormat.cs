namespace PrinterApp.Printing.Recipes;

/// <summary>The form in which the pages travel to the printer.</summary>
public enum PrintFormat
{
    PwgRaster,
    AppleRaster,

    /// <summary>Holds a single page: a document becomes as many jobs as it has pages.</summary>
    Jpeg,
}

public static class PrintFormats
{
    public static string MimeType(this PrintFormat format) => format switch
    {
        PrintFormat.PwgRaster => "image/pwg-raster",
        PrintFormat.AppleRaster => "image/urf",
        PrintFormat.Jpeg => "image/jpeg",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
