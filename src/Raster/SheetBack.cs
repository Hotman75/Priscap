namespace PrinterApp.Raster;

/// <summary>How a printer wants to receive the back of a sheet (PWG 5102.4, section 5.1.1).</summary>
public enum SheetBack
{
    Normal,
    Flipped,
    Rotated,
    ManualTumble,
}
