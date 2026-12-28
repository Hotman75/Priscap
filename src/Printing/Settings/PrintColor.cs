namespace PrinterApp.Printing.Settings;

public enum PrintColor
{
    Color,

    /// <summary>Shades of gray, with the inks the printer prefers: often a little color along with the black.</summary>
    BlackAndWhite,

    /// <summary>Shades of gray that spare the color inks.</summary>
    BlackInkOnly,

    /// <summary>Shades of gray made of the color inks, for when the black one is empty.</summary>
    ColorInksOnly,
}
