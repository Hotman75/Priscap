using PrinterApp.Export.Texts;
using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Sheets;

/// <summary>A page ready to be looked at: straight, on white paper, measured in CSS pixels.</summary>
/// <param name="Picture">In Rgb24.</param>
/// <param name="Width">In CSS pixels.</param>
/// <param name="Height">In CSS pixels.</param>
internal sealed record Sheet(PixelImage Picture, int Width, int Height, IReadOnlyList<SheetWord> Words)
{
    /// <summary>Pixels of the picture per CSS pixel.</summary>
    public double Scale => (double)Picture.Width / Width;
}

/// <param name="Box">Upright.</param>
/// <param name="IsFollowedBySpace">False in the middle of a sentence written without spaces.</param>
/// <param name="Dot">Where the dot of a list that stands before the word starts. Null when there is none.</param>
internal sealed record SheetWord(string Text, Box Box, bool IsFollowedBySpace = true, double? Dot = null)
{
    /// <summary>A reader may give a half of a pair of characters, which no file can hold.</summary>
    public string Text { get; } = OfficeFile.Clean(Text).Trim();

    /// <summary>The place that was read alone, when the page was read without this word: it then has to look like what is there.</summary>
    public Box? ReadAgainIn { get; init; }
}
