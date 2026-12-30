using System.Numerics;

namespace PrinterApp.Editing.Pages;

/// <summary>A picture laid over a part of a page, such as a line of text written again.</summary>
/// <param name="Source">Its file, of a single picture, by its place in the document.</param>
/// <param name="ToPage">From the points of the picture to those of the page of the source: it follows the page when it is turned or cropped.</param>
public readonly record struct PagePatch(int Source, Matrix3x2 ToPage);

/// <summary>Where a picture is laid, in fractions of the page as it is shown.</summary>
public readonly record struct PatchPlace(double Left, double Top, double Width, double Height);
