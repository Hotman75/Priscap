using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>A part of the page to write, and where it stands on the paper.</summary>
internal abstract record Block(Box Box);

/// <summary>A paragraph, a heading, or a line alone.</summary>
/// <param name="LineHeight">In CSS pixels.</param>
/// <param name="Dot">Where the dot of the item starts. Null when it is not one.</param>
/// <param name="Ends">The lines that end where they do on purpose, and not for want of room.</param>
internal sealed record Passage(Box Box, IReadOnlyList<string> Lines, Look Look, Shade Color, double LineHeight, double? Dot, IReadOnlyList<int> Ends) : Block(Box)
{
    /// <summary>The bold words at its start, when the others are not. Empty when there are none.</summary>
    public string BoldLead { get; init; } = "";

    /// <summary>How much farther than the first line the others start, in CSS pixels: under the text of a numbered step, not under its number.</summary>
    public double Hanging { get; init; }

    public string Text => string.Join(' ', Lines);
}

/// <summary>A list with dots.</summary>
internal sealed record Listing(Box Box, IReadOnlyList<Passage> Items) : Block(Box);

/// <param name="Columns">Where each one starts, then where the last one ends.</param>
/// <param name="RowHeight">In CSS pixels.</param>
/// <param name="Heading">What is behind its first row. Null when that row is like the others.</param>
/// <param name="Line">Around each cell. Null for a table without lines.</param>
/// <param name="Strips">One for each row.</param>
internal sealed record Table(Box Box, IReadOnlyList<IReadOnlyList<Cell>> Rows, IReadOnlyList<double> Columns, double RowHeight, Shade? Heading, Shade? Line, IReadOnlyList<Strip> Strips) : Block(Box);

/// <summary>How a row of a table is drawn.</summary>
/// <param name="Color">Behind it. Null for the paper.</param>
/// <param name="Under">The line under it. Null when there is none.</param>
internal readonly record struct Strip(Shade? Color, Shade? Under);

/// <param name="Look">Null for an empty cell, as its color.</param>
/// <param name="Margin">Before its text. Null when it is not known.</param>
/// <param name="Unread">What to show of the ink that could not be read, after the text if there is one.</param>
/// <param name="Photos">Before the text.</param>
internal sealed record Cell(string Text, Side Side, Look? Look, Shade? Color, double? Margin = null, Box? Unread = null, IReadOnlyList<Picture>? Photos = null)
{
    public bool IsBold => Look?.IsBold == true;

    /// <summary>Its text, as it is on the paper. Empty when it has none.</summary>
    public IReadOnlyList<CellLine> Lines { get; init; } = [];
}

/// <summary>Where a text leans. The start is on the left, or on the right for a page read from there.</summary>
internal enum Side { Start, Center, End }

/// <summary>A place to write in.</summary>
/// <param name="Label">Above it. Null when there is none.</param>
internal sealed record Field(Box Box, Frame Frame, Passage? Label) : Block(Box);

/// <summary>A box to tick, or a round one.</summary>
/// <param name="Label">After it. Null when there is none.</param>
internal sealed record Tick(Box Box, Frame Frame, bool IsRound, Passage? Label) : Block(Box);

internal sealed record Button(Box Box, string Text, Look Look, Shade Color, Surface Surface) : Block(Box);

/// <summary>Blocks inside of a frame, or over a color.</summary>
internal sealed record Area(Box Box, IReadOnlyList<Block> Content, Surface Surface) : Block(Box)
{
    public Edges Edges { get; init; } = Edges.None;
}

/// <param name="Text">What was read in it, and stays in the picture.</param>
/// <param name="IsUnread">For a text that could not be read.</param>
internal sealed record Picture(Box Box, string Text, bool IsUnread) : Block(Box)
{
    /// <summary>Whether a text in it could not be read, next to the one that was.</summary>
    public bool HasUnread { get; init; }

    /// <summary>Where each line of its text stands.</summary>
    public IReadOnlyList<PictureText> Lines { get; init; } = [];
}

/// <param name="Foot">Where its letters stand.</param>
/// <param name="Size">Of its letters.</param>
internal sealed record PictureText(string Text, Box Box, double Foot, double Size);

/// <param name="IsDotted">It leads from a text to another one on the same line.</param>
internal sealed record Divider(Box Box, Shade Line, double Thickness, bool IsDotted) : Block(Box);

/// <summary>A block, and the upright line that stands before it.</summary>
/// <param name="IsBetween">Whether it sets two columns apart.</param>
internal sealed record Ruled(Box Box, Block Content, Divider Line, bool IsBetween) : Block(Box);

/// <summary>One under the other.</summary>
internal sealed record Pile(Box Box, IReadOnlyList<Block> Content) : Block(Box);

/// <summary>Side by side.</summary>
internal sealed record Row(Box Box, IReadOnlyList<Block> Content) : Block(Box);
