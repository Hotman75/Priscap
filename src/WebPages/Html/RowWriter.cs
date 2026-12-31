using System.Xml.Linq;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Writes blocks that stand side by side: short ones on a line that wraps, others in columns.</summary>
internal sealed class RowWriter(PageContext page, BlockWriter blocks)
{
    private readonly DividerWriter _dividers = new(page);

    /// <summary>In CSS pixels: a wider gap sets two groups apart.</summary>
    private const double GroupGap = 60;

    /// <summary>Links stand in a band, or near the top of the page.</summary>
    private const double Top = 150;

    public XElement Write(Row row, Reach reach, double? above)
    {
        if (row.Content.Any(b => b is Divider { IsDotted: true })) return WriteLeader(row, above);
        double[] gaps = [.. row.Content.Zip(row.Content.Skip(1), (a, b) => b.Box.X - a.Box.Right)];
        return row.Content.All(IsShort) ? WriteLine(row, gaps, reach, above) : WriteColumns(row, gaps, reach, above);
    }

    private static bool IsShort(Block block) => block is Button or Passage { Lines.Count: 1 };

    /// <summary>One line on any screen: the dots become shorter.</summary>
    private XElement WriteLeader(Row row, double? above) => Element.Of("div",
        page.Styles.Class("leading", ("margin-top", Element.Pixels(above)), ("display", "flex"), ("align-items", "baseline"), ("gap", "6px")),
        [.. row.Content.Select(b => b switch
        {
            Divider divider => _dividers.WriteLeader(divider),
            // Not made larger, nor smaller, by the room there is.
            Picture => Element.Of("div", page.Styles.Class("kept", ("flex", "none"), ("width", Element.Pixels(b.Box.Width))), blocks.Write(b, null, null)),
            _ => blocks.Write(b, null, null),
        })]);

    private XElement WriteLine(Row row, double[] gaps, Reach reach, double? above)
    {
        var widest = Array.IndexOf(gaps, gaps.Max());
        // The second group goes up to the end of the page.
        var isSplit = row.Content[^1].Box.Right > reach.End - 12 && gaps[widest] > GroupGap;
        var style = page.Styles.Class("line",
            ("margin-top", Element.Pixels(above)), ("display", "flex"), ("flex-wrap", "wrap"), ("align-items", "center"),
            ("justify-content", isSplit ? "space-between" : null), ("gap", "8px 24px"));
        return Element.Of("div", style, isSplit
            ? [WriteGroup([.. row.Content.Take(widest + 1)], gaps[..widest]), WriteGroup([.. row.Content.Skip(widest + 1)], gaps[(widest + 1)..])]
            : [WriteGroup(row.Content, gaps)]);
    }

    private XElement? WriteGroup(IReadOnlyList<Block> group, double[] gaps)
    {
        if (group.Count == 1) return blocks.Write(group[0], null, null);
        var gap = Element.Pixels(Math.Max(0, Figures.Median(gaps)));
        if (AreLinks(group))
        {
            return Element.Of("nav", page.Styles.Class("menu", ("display", "flex"), ("flex-wrap", "wrap"), ("gap", $"8px {gap}")), [.. group.Cast<Passage>().Select(p =>
                Element.Of("a", page.Styles.Class("link", ("color", page.Styles.Color(p.Color)), ("font-weight", p.Look.IsBold ? "700" : null), ("font-style", p.Look.IsItalic ? "italic" : null)), Element.Attribute("href", "#"), PassageWriter.WriteText(p)))]);
        }
        return Element.Of("div", page.Styles.Class("group", ("display", "flex"), ("flex-wrap", "wrap"), ("align-items", "center"), ("gap", $"8px {gap}")),
            [.. group.Select(b => blocks.Write(b, null, null))]);
    }

    private bool AreLinks(IReadOnlyList<Block> group) =>
        group.All(b => b is Passage p && page.HeadingLevel(p) == 0)
        && (page.Bands.Any(b => b.Box.Holds(group[0].Box)) || group.Count >= 3 && group[0].Box.Y < Top);

    private XElement WriteColumns(Row row, double[] gaps, Reach reach, double? above)
    {
        var columns = row.Content;
        var gap = Math.Max(0, Math.Round(Figures.Median(gaps)));
        // A text stops a little before the end of its column.
        if (gap > 26 && columns.SkipLast(1).Any(c => c is Passage or Pile or Listing)) gap = Math.Max(20, Math.Round(gap * 0.65));
        // Nor does it fill it: the next column starts where it does on the paper.
        Reach[] reaches = [.. columns.Select((c, i) => new Reach(c.Box.X, Math.Max(c.Box.X + 1,
            i + 1 < columns.Count ? columns[i + 1].Box.X - gap : reach.End - c.Box.Right < 40 ? Math.Max(reach.End, c.Box.Right) : c.Box.Right)))];
        var widest = reaches.Max(r => r.Width);
        var template = widest - reaches.Min(r => r.Width) < 0.05 * widest
            ? $"repeat({Element.Number(columns.Count)},1fr)"
            : string.Join(' ', reaches.Select(r => $"{Element.Number(Math.Max(1, r.Width))}fr"));
        var style = page.Styles.Class("grid",
            ("margin-top", Element.Pixels(above)), ("display", "grid"), ("grid-template-columns", template),
            ("gap", $"16px {Element.Pixels(gap)}"), ("align-items", AreCentered(columns) ? "center" : null));
        return Element.Of("div", style, [.. columns.Select((c, i) => c is Area or Ruled ? blocks.Write(c, reaches[i], null) : Element.Of("div", null, blocks.Write(c, reaches[i], null)))]);
    }

    private static bool AreCentered(IReadOnlyList<Block> columns) =>
        columns.Max(c => c.Box.MiddleY) - columns.Min(c => c.Box.MiddleY) < 14 && columns.Max(c => c.Box.Height) > 1.3 * columns.Min(c => c.Box.Height);
}
