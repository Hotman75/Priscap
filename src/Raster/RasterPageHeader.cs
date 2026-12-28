namespace PrinterApp.Raster;

/// <summary>What both formats say about a page.</summary>
public abstract record RasterPageHeader
{
    /// <summary>In pixels, for the whole sheet: neither format has margins.</summary>
    public required int Width { get; init; }

    public required int Height { get; init; }

    public required RasterColorSpace ColorSpace { get; init; }

    public Sides Sides { get; init; }

    public RasterQuality Quality { get; init; }

    /// <summary>The IPP keyword, such as "stationery"; empty to let the printer choose.</summary>
    public string MediaType { get; init; } = "";

    public int BytesPerPixel => ColorSpace == RasterColorSpace.Srgb ? 3 : 1;

    public int BytesPerLine => checked(Width * BytesPerPixel);

    internal virtual void Check()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Width, RasterWriter.MaximumWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Height);
        CheckDefined(ColorSpace);
        CheckDefined(Sides);
        CheckDefined(Quality);
    }

    private static void CheckDefined<T>(T value) where T : struct, Enum
    {
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value), value, $"Unknown {typeof(T).Name}.");
    }
}
