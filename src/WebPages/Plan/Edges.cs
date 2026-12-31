namespace PrinterApp.WebPages.Plan;

/// <summary>The lines drawn along the sides of an area, as the thick one at the start of a note. Null for a side without one.</summary>
internal sealed record Edges(Divider? Left, Divider? Top, Divider? Right, Divider? Bottom)
{
    /// <summary>In CSS pixels.</summary>
    private const double Near = 6;

    /// <summary>Of the side: a shorter line is only something that stands there.</summary>
    private const double LeastPart = 0.8;

    public static readonly Edges None = new(null, null, null, null);

    /// <param name="content">The lines that are found are taken away.</param>
    public static Edges Take(Box area, List<Block> content)
    {
        // One after the other: in a thin area, a line may be close to both sides.
        var left = Take(content, l => IsUpright(l, area) && Math.Abs(l.Box.X - area.X) < Near);
        var top = Take(content, l => IsFlat(l, area) && Math.Abs(l.Box.Y - area.Y) < Near);
        var right = Take(content, l => IsUpright(l, area) && Math.Abs(l.Box.Right - area.Right) < Near);
        var bottom = Take(content, l => IsFlat(l, area) && Math.Abs(l.Box.Bottom - area.Bottom) < Near);
        return new(left, top, right, bottom);
    }

    /// <summary>What the lines leave of the area.</summary>
    public Box Inside(Box area)
    {
        var (left, top) = (Left?.Thickness ?? 0, Top?.Thickness ?? 0);
        return new(area.X + left, area.Y + top, area.Width - left - (Right?.Thickness ?? 0), area.Height - top - (Bottom?.Thickness ?? 0));
    }

    private static Divider? Take(List<Block> content, Func<Divider, bool> which)
    {
        var line = content.OfType<Divider>().FirstOrDefault(l => !l.IsDotted && which(l));
        if (line is not null) content.Remove(line);
        return line;
    }

    private static bool IsUpright(Divider line, Box area) => line.Box.Height > line.Box.Width && line.Box.Height >= LeastPart * area.Height;

    private static bool IsFlat(Divider line, Box area) => line.Box.Width > line.Box.Height && line.Box.Width >= LeastPart * area.Width;
}
