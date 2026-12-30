namespace PrinterApp.Export.Texts;

internal enum TextSide { Start, Center, End }

/// <summary>In points.</summary>
/// <param name="Parts">More than one for the cells of a row: each of them stands at its own place.</param>
/// <param name="Before">The empty space above.</param>
/// <param name="LineHeight">From the foot of a line to the foot of the next one.</param>
/// <param name="Indent">Of all the lines, from the margin.</param>
/// <param name="FirstIndent">Of the first line, from the others.</param>
/// <param name="EndIndent">Of all the lines, from the other margin.</param>
/// <param name="Place">Where it stands on the page.</param>
internal sealed record TextParagraph(
    IReadOnlyList<TextPart> Parts, double Size, double Before, double LineHeight, double Indent, double FirstIndent, double EndIndent, TextSide Side, bool IsRightToLeft, TextPlace Place);

/// <summary>In points, from the side where the reading starts, and from the top.</summary>
/// <param name="Foot">Of the first line.</param>
/// <param name="Lines">How many there are.</param>
internal sealed record TextPlace(double Lead, double Trail, double Foot, int Lines);

/// <summary>What is written on a page, ready for a text editor. In points.</summary>
/// <param name="Lead">The margin on the side where the reading starts.</param>
/// <param name="Trail">The margin on the other side.</param>
internal sealed record TextPage(double Width, double Height, double Top, double Bottom, double Lead, double Trail, bool IsRightToLeft, IReadOnlyList<TextParagraph> Paragraphs);
