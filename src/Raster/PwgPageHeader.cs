using PrinterApp.Imaging;

namespace PrinterApp.Raster;

/// <summary>
/// The page header of PWG 5102.4, section 4.3. The number of copies, the finishings and the orientation are left at 0
/// in the file: they belong to the job, and a printer could apply them twice.
/// </summary>
public sealed record PwgPageHeader : RasterPageHeader
{
    /// <summary>In pixels per inch, across the paper path.</summary>
    public required int HorizontalResolution { get; init; }

    public required int VerticalResolution { get; init; }

    /// <summary>In points of 1/72 inch.</summary>
    public required int PageWidth { get; init; }

    public required int PageHeight { get; init; }

    /// <summary>The name of PWG 5101.1, such as "iso_a4_210x297mm"; empty for the default size.</summary>
    public string PageSizeName { get; init; } = "";

    /// <summary>Only announces what was done to the pixels.</summary>
    public PageTransform Transform { get; init; }

    public string MediaColor { get; init; } = "";

    /// <summary>In grams per square metre, or 0.</summary>
    public int MediaWeight { get; init; }

    /// <summary>The tray, from table 5; 0 to let the printer choose.</summary>
    public int MediaPosition { get; init; }

    public bool IsLongEdgeFirst { get; init; }

    /// <summary>The IPP keyword, such as "photo" or "text-and-graphic".</summary>
    public string PrintContentOptimize { get; init; } = "";

    public string RenderingIntent { get; init; } = "";

    /// <summary>The part of the bitmap that is not empty, after the transform; null if it is unknown.</summary>
    public PixelRectangle? ImageBox { get; init; }

    /// <summary>
    /// Repeats the page size in bytes 292 to 299. The standard reserves them for 0, but CUPS fills them and so do the
    /// official samples of the PWG: this is what printers are used to.
    /// </summary>
    public bool HasLegacyImagingBox { get; init; } = true;

    internal override void Check()
    {
        base.Check();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(HorizontalResolution);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(VerticalResolution);
        ArgumentOutOfRangeException.ThrowIfNegative(PageWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(PageHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(MediaWeight);
        ArgumentOutOfRangeException.ThrowIfNegative(MediaPosition);
        if (ImageBox is { } box && (box.X < 0 || box.Y < 0 || box.Width <= 0 || box.Height <= 0 || box.Width > Width - box.X || box.Height > Height - box.Y))
            throw new ArgumentException("The image box is outside the page.");
    }
}
