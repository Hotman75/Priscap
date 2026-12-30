using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>A word written again, with what follows it on its line.</summary>
/// <param name="Picture">What replaces that part of the page.</param>
/// <param name="Place">In pixels of the page that was given.</param>
/// <param name="Family">The font it was written with.</param>
/// <param name="Families">Those of this computer, the closest to the word first.</param>
/// <param name="Fits">False if the line now runs into what is next to it, or out of the page.</param>
public sealed record TextCorrection(PixelImage Picture, PixelRectangle Place, string Family, IReadOnlyList<string> Families, bool Fits);
