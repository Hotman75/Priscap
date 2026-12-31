using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>What is drawn on a page besides its letters.</summary>
internal abstract record Shape(Box Box)
{
    public virtual Shape Mirror(double width) => this with { Box = Box.Mirror(width) };
}

/// <summary>A plain color, or one that changes evenly.</summary>
/// <param name="Color">In its middle.</param>
/// <param name="Children">The shapes inside of it that are filled too.</param>
internal sealed record Fill(Box Box, Shade Color, Gradient? Gradient, double Radius, IReadOnlyList<Shape> Children) : Shape(Box)
{
    public override Shape Mirror(double width) => this with { Box = Box.Mirror(width), Children = [.. Children.Select(c => c.Mirror(width))] };
}

/// <summary>What has too many colors to be anything else.</summary>
/// <param name="IsUnread">For a text that could not be read: it is only shown.</param>
internal sealed record Photo(Box Box, bool IsUnread = false) : Shape(Box);

/// <summary>A line that goes all around.</summary>
/// <param name="IsDashed">Or dotted.</param>
internal sealed record Frame(Box Box, Shade Line, double Thickness, double Radius, bool IsDashed = false) : Shape(Box);

/// <summary>A frame with other lines across it.</summary>
/// <param name="Columns">Where its upright lines are, from the left.</param>
/// <param name="Rows">Where its level lines are, from the top.</param>
/// <param name="Unread">The places inside of its cells whose ink could not be read.</param>
internal sealed record Grid(Box Box, Shade Line, IReadOnlyList<double> Columns, IReadOnlyList<double> Rows, IReadOnlyList<Box> Unread) : Shape(Box)
{
    /// <returns>Null for a place whose middle is not in the table.</returns>
    public Box? CellAt(Box place)
    {
        var (column, row) = (Columns.Count(c => c < place.MiddleX), Rows.Count(r => r < place.MiddleY));
        return column > 0 && column < Columns.Count && row > 0 && row < Rows.Count ? Box.Between(Columns[column - 1], Rows[row - 1], Columns[column], Rows[row]) : null;
    }

    public override Shape Mirror(double width) => this with
    {
        Box = Box.Mirror(width), Columns = [.. Columns.Reverse().Select(c => width - c)], Unread = [.. Unread.Select(u => u.Mirror(width))],
    };
}

/// <summary>A line alone, from side to side or from the top to the bottom.</summary>
/// <param name="IsDotted">Such as those that lead from a name to its price.</param>
internal sealed record Rule(Box Box, Shade Line, double Thickness, bool IsDotted = false) : Shape(Box)
{
    public bool IsUpright => Box.Height > Box.Width;
}

/// <summary>From the top to the bottom, or from the left to the right.</summary>
internal sealed record Gradient(bool IsUpright, Shade From, Shade To);
