using PrinterApp.Imaging.Ink;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Recipes;

/// <summary>Everything decided about a print before its first pixel is drawn.</summary>
/// <param name="Settings">What will really be asked, once adapted to the printer.</param>
/// <param name="Resolution">In pixels per inch, in both directions.</param>
/// <param name="SendsColorPixels">True even for a gray print when the printer takes no gray pixels.</param>
/// <param name="Adapted">The settings that differ from what the user asked for.</param>
public sealed record PrintRecipe(
    PrintSettings Settings,
    ColorRecipe Color,
    PrintFormat Format,
    int Resolution,
    bool SendsColorPixels,
    SheetBack SheetBack,
    IReadOnlyList<PrintSetting> Adapted)
{
    /// <summary>What may be named in a request: a printer refuses attributes it does not know.</summary>
    public required AnnouncedAttributes Announced { get; init; }

    /// <summary>A photo keeps all its ink, and so does whatever is printed on glossy paper.</summary>
    public InkSaving InkSaving => Settings.Paper.IsForPictures ? InkSaving.None : Settings.InkSaving;

    /// <summary>The most copies the printer makes itself. 1 when it makes none.</summary>
    public int MostCopies { get; init; } = 1;

    /// <summary>A printer that only takes pictures gets each side as a job of its own.</summary>
    public bool HasOneSidePerJob => Format == PrintFormat.Jpeg;

    /// <summary>The printer lets a job be opened first and filled afterwards, which gives a number to follow and to cancel.</summary>
    public bool OpensJobFirst { get; init; }
}

public sealed record AnnouncedAttributes(bool Sides, bool Quality, bool PaperType, bool Tray, bool UnscaledPages);
