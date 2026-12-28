using PrinterApp.Editing.Pages;

namespace PrinterApp.App.Work;

/// <summary>What was seen on a page when it was scanned.</summary>
/// <param name="Slant">The one that the page has to have for the content to be where it is said.</param>
internal sealed record PageNote(double Slant, CropBox? Content, bool IsBlank, bool IsStuck);
