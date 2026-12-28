namespace PrinterApp.Raster;

/// <summary>
/// The page header of Apple Raster. It has no field for the transform of a back: the printer relies on what it
/// announced (see <see cref="SheetBackKeywords.FromUrf"/>), so the pixels alone must be transformed.
/// </summary>
public sealed record UrfPageHeader : RasterPageHeader
{
    /// <summary>In pixels per inch, the same in both directions.</summary>
    public required int Resolution { get; init; }

    /// <summary>The tray, from 1 to 255 as in IS of urf-supported; 0 to let the printer choose.</summary>
    public int MediaPosition { get; init; }

    internal override void Check()
    {
        base.Check();
        if (ColorSpace == RasterColorSpace.Black) throw new ArgumentException("Apple Raster has no black color space: use gray.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Resolution);
        ArgumentOutOfRangeException.ThrowIfNegative(MediaPosition);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MediaPosition, byte.MaxValue);
    }
}
