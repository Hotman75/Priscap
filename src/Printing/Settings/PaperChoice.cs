using PrinterApp.Layout;

namespace PrinterApp.Printing.Settings;

/// <summary>The paper to print on, in hundredths of a millimeter.</summary>
/// <param name="Width">Of the sheet held upright.</param>
/// <param name="Type">The IPP keyword, such as "stationery". Always given: on some printers it decides which inks are used.</param>
public sealed record PaperChoice(int Width, int Height, string Type)
{
    public const string Plain = "stationery";

    public static PaperChoice A4 { get; } = new(21000, 29700, Plain);

    /// <summary>The IPP keyword of the tray. Null lets the printer choose.</summary>
    public string? Tray { get; init; }

    /// <summary>The edges left white. Null when the printer does not tell them.</summary>
    public PaperMargins? Margins { get; init; }

    public bool IsPhotographic => Type.StartsWith("photographic", StringComparison.Ordinal);

    /// <summary>Also true for the glossy papers that makers name their own way, such as "com.hp.brochure-glossy".</summary>
    public bool IsForPictures => Type.Contains("photo", StringComparison.OrdinalIgnoreCase) || Type.Contains("gloss", StringComparison.OrdinalIgnoreCase);

    public SheetFormat Format => Margins is { } m
        ? SheetFormat.FromHundredthsOfMillimeter(Width, Height, m.Left, m.Top, m.Right, m.Bottom)
        : SheetFormat.FromHundredthsOfMillimeter(Width, Height);
}

/// <summary>In hundredths of a millimeter; all 0 for a borderless page.</summary>
public readonly record struct PaperMargins(int Left, int Top, int Right, int Bottom);
