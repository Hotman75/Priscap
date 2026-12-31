using System.Xml.Linq;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Writes the blocks of a page, whatever they are, and what is inside of them.</summary>
internal sealed class BlockWriter
{
    /// <summary>In CSS pixels: two texts that start at the same place.</summary>
    private const double UnderText = 4;

    private readonly PageContext _page;
    private readonly PassageWriter _passages;
    private readonly PictureWriter _pictures;
    private readonly TableWriter _tables;
    private readonly ControlWriter _controls;
    private readonly RowWriter _rows;
    private readonly DividerWriter _dividers;

    public BlockWriter(PageContext page, CancellationToken cancellation)
    {
        (_page, _passages, _pictures, _controls) = (page, new(page), new(page, cancellation), new(page));
        (_tables, _rows, _dividers) = (new(page, _pictures), new(page, this), new(page));
    }

    /// <param name="reach">Of the column that the block is in. Null when it is as wide as the block.</param>
    /// <param name="above">What stays empty over it, in CSS pixels. Null for nothing.</param>
    /// <returns>Null when there is nothing to show.</returns>
    public XElement? Write(Block block, Reach? reach, double? above)
    {
        var column = reach ?? new(block.Box.X, block.Box.Right);
        if (block is not (Tick { IsRound: true } or Pile or Row or Ruled)) _controls.EndChoice();
        return block switch
        {
            Passage passage => _passages.Write(passage, reach, above),
            Listing list => _passages.Write(list, column, above),
            Table table => _tables.Write(table, column, above),
            Field field => _controls.Write(field, above),
            Tick tick => _controls.Write(tick, above),
            Button button => _controls.Write(button, above),
            Picture picture => _pictures.Write(picture, reach, above),
            Divider divider => _dividers.Write(divider, column, above),
            Area area => WriteArea(area, above),
            Ruled ruled => WriteRuled(ruled, column, above),
            Pile pile => Element.Of("div", _page.Styles.Class("pile", ("margin-top", Element.Pixels(above)), ("text-align", LeansToEnd(pile) ? "end" : null)), [.. WritePile(pile.Content, column)]),
            Row row => _rows.Write(row, column, above),
            _ => null,
        };
    }

    /// <summary>What is cut out of some blocks, without anything around it.</summary>
    public IEnumerable<XElement?> WriteContent(IReadOnlyList<Block> blocks, Reach reach)
    {
        if (blocks.Count == 0) return [];
        var content = LayoutCutter.Cut(blocks);
        return WriteWhole(content, reach);
    }

    private IEnumerable<XElement?> WritePile(IReadOnlyList<Block> content, Reach reach) =>
        content.Select((b, i) => i == 0
            ? Write(b, Apart.Place(content, i, reach) ?? reach, null)
            : Write(b, StartUnder(content[i - 1], b, reach) ?? Apart.Place(content, i, reach) ?? reach, Math.Max(0, b.Box.Y - content[i - 1].Box.Bottom)));

    /// <summary>A text written under the second one of a line, as the place under the name of an event, stays under it.</summary>
    /// <returns>Null for any other block.</returns>
    private static Reach? StartUnder(Block above, Block block, Reach reach)
    {
        if (block is not Passage || above is not Row { Content: [Passage, Passage second, ..] row } || !row.All(b => b is Passage) || Math.Abs(second.Box.X - block.Box.X) >= UnderText) return null;
        var indent = second.Box.X - reach.Start;
        return indent > 0 && indent < Reach.LargestIndent * reach.Width ? new(second.Box.X, reach.End) { Indent = indent } : null;
    }

    private XElement WriteRuled(Ruled ruled, Reach reach, double? above)
    {
        var (line, start) = (ruled.Line, ruled.Content.Box.X);
        return Element.Of("div", _page.Styles.Class(ruled.IsBetween ? "between" : "ruled",
            ("margin-top", Element.Pixels(above)),
            ("border-inline-start", Edge(line)),
            ("padding-inline-start", Element.Pixels(Math.Max(0, start - line.Box.X - line.Thickness)))), [.. WriteWhole(ruled.Content, new(start, Math.Max(start + 1, reach.End)))]);
    }

    /// <summary>As a border.</summary>
    public string? Edge(Divider? line) => line is null ? null : $"{Element.Pixels(line.Thickness)} solid {_page.Styles.Color(line.Line)}";

    private IEnumerable<XElement?> WriteWhole(Block block, Reach reach) => block is Pile pile ? WritePile(pile.Content, reach) : [Write(block, reach, null)];

    /// <summary>Lines that all end at the same place, and start anywhere.</summary>
    private static bool LeansToEnd(Pile pile) =>
        pile.Content.Count > 1 && pile.Content.All(b => b is Passage)
        && pile.Content.Max(b => b.Box.Right) - pile.Content.Min(b => b.Box.Right) < 5 && pile.Content.Max(b => b.Box.X) - pile.Content.Min(b => b.Box.X) > 12;

    private XElement WriteArea(Area area, double? above)
    {
        var (box, content, surface, edges) = (area.Edges.Inside(area.Box), area.Content, area.Surface, area.Edges);
        var (side, over, under) = (0.0, 0.0, 0.0);
        if (content.Count > 0)
        {
            var inside = Box.Around(content.Select(c => c.Box));
            side = FindMargin(box, inside, content);
            over = Math.Max(0, inside.Y - box.Y);
            under = Math.Min(Math.Max(0, box.Bottom - inside.Bottom), over + 14);
        }
        var style = _page.Styles.Class("area",
            ("margin-top", Element.Pixels(above)),
            ("background", _page.BackgroundOf(surface)),
            ("border", surface.Line is { } line ? $"{Element.Pixels(Math.Max(1, surface.Thickness - 1))} {(surface.IsDashed ? "dashed" : "solid")} {_page.Styles.Color(line)}" : null),
            ("border-inline-start", Edge(edges.Left)),
            ("border-top", Edge(edges.Top)),
            ("border-inline-end", Edge(edges.Right)),
            ("border-bottom", Edge(edges.Bottom)),
            ("border-radius", Element.Pixels(surface.Radius)),
            ("min-height", content.Count == 0 ? Element.Pixels(area.Box.Height) : null),
            ("padding", content.Count == 0 ? null : $"{Element.Pixels(over)} {Element.Pixels(side)} {Element.Pixels(under)}"));
        return Element.Of("div", style, [.. WriteContent(content, new(box.X + side, box.Right - side))]);
    }

    private static double FindMargin(Box box, Box inside, IReadOnlyList<Block> content)
    {
        var (before, after) = (inside.X - box.X, box.Right - inside.Right);
        var margin = Math.Max(0, Math.Round(after > 4 ? Math.Min(before, Math.Max(after, 8)) : before));
        // Around centered texts, the margin would only be what they leave.
        return margin > 24 && content.All(c => Math.Abs(c.Box.MiddleX - box.MiddleX) < 6) ? 14 : margin;
    }
}
