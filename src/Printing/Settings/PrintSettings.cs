using PrinterApp.Raster;

namespace PrinterApp.Printing.Settings;

/// <summary>What the user chose for a print, apart from the layout of the pages.</summary>
public sealed record PrintSettings
{
    public PaperChoice Paper { get; init; } = PaperChoice.A4;

    public PrintColor Color { get; init; }

    public Sides Sides { get; init; }

    public PrintQuality Quality { get; init; } = PrintQuality.Normal;

    public int Copies { get; init; } = 1;

    /// <summary>1 2 3 1 2 3, rather than 1 1 2 2 3 3.</summary>
    public bool Collated { get; init; } = true;
}
