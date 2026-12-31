using System.Xml.Linq;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

internal sealed class TableWriter(PageContext page, PictureWriter pictures)
{
    /// <summary>With as many columns, a table goes past the side of a phone: it slides there, and the page does not.</summary>
    private const int Many = 5;

    /// <summary>The part of its column that a table covers when it is meant to be narrower.</summary>
    private const double Narrow = 0.85;

    public XElement Write(Table table, Reach reach, double? above)
    {
        var isNarrow = table.Box.Width < Narrow * reach.Width;
        var isWide = table.Columns.Count - 1 >= Many;
        var cells = table.Rows.SelectMany(r => r).ToArray();
        // One size for the table: those of its cells would only show how they were measured.
        var look = cells.Select(c => c.Look).OfType<Letters.Look>().GroupBy(l => l.Size).MaxBy(g => g.Count())?.First();
        var style = page.Styles.Class("table",
            ("margin-top", isWide ? null : Element.Pixels(above)),
            ("max-width", isNarrow ? Element.Pixels(table.Box.Width) : null),
            ("margin-inline-start", isNarrow && table.Box.X - reach.Start > reach.End - table.Box.Right + 24 ? "auto" : null),
            ("border", LineOf(table)),
            ("font-size", look is null ? null : page.SizeOf(look)));
        double[] margins = [.. cells.Where(c => c.Side == Side.Start).Select(c => c.Margin).OfType<double>()];
        var margin = margins.Length > 0 ? Math.Max(0, Math.Round(margins.Min())) : 0;
        var hasHeading = table.Heading is not null;
        var element = Element.Of("table", style,
            Columns(table.Columns),
            hasHeading ? Element.Of("thead", null, Row(table, 0, margin)) : null,
            Element.Of("tbody", null, [.. Enumerable.Range(0, table.Rows.Count).Skip(hasHeading ? 1 : 0).Select(i => Row(table, i, margin))]));
        return isWide ? Element.Of("div", page.Styles.Class("slide", ("margin-top", Element.Pixels(above)), ("overflow-x", "auto")), element) : element;
    }

    private static XElement Columns(IReadOnlyList<double> places) => Element.Of("colgroup", null, [.. places.Zip(places.Skip(1), (left, right) =>
        Element.Void("col", null, Element.Attribute("style", $"width:{Element.Number((right - left) / (places[^1] - places[0]) * 100)}%")))]);

    private XElement Row(Table table, int index, double margin)
    {
        var isHeading = index == 0 && table.Heading is not null;
        var strip = table.Strips[index];
        var color = (isHeading ? table.Heading : strip.Color) is { } shade ? page.Styles.Color(shade) : null;
        var line = LineOf(table);
        var under = line is null && strip.Under is { } drawn ? $"1px solid {page.Styles.Color(drawn)}" : null;
        var style = page.Styles.Class(isHeading ? "head" : "row", ("background", color == "#fff" ? null : color), ("height", Element.Pixels(table.RowHeight)));
        return Element.Of("tr", style, [.. table.Rows[index].Select(c => Write(c, isHeading, line, under, margin))]);
    }

    private XElement Write(Cell cell, bool isHeading, string? line, string? under, double margin)
    {
        var side = cell.Side switch { Side.End => "end", Side.Center => "center", _ => isHeading ? "start" : null };
        var style = page.Styles.Class("cell",
            ("text-align", side),
            ("border", line),
            ("border-bottom", under),
            ("padding", margin > 0 ? $"4px {Element.Pixels(margin)}" : "2px 0"),
            ("color", cell.Color is { } color ? page.ColorOf(color) : null),
            ("font-weight", (isHeading, cell.IsBold) switch { (false, true) => "700", (true, false) when cell.Look is not null => "400", _ => null }),
            ("font-style", cell.Look?.IsItalic == true ? "italic" : null));
        object?[] content = [.. (cell.Photos ?? []).Select(pictures.WriteInCell), .. WriteLines(cell), cell.Unread is { } unread ? pictures.WriteInCell(new(unread, "", true)) : null];
        return Element.Of(isHeading ? "th" : "td", style, isHeading ? Element.Attribute("scope", "col") : null, content);
    }

    /// <summary>Only the lines that end on purpose do so on any screen.</summary>
    private static IEnumerable<object> WriteLines(Cell cell) =>
        cell.Lines.SelectMany((l, i) => i + 1 == cell.Lines.Count ? (object[])[l.Text] : l.GoesOn ? [l.Text + " "] : [l.Text, Element.Void("br", null)]);

    private string? LineOf(Table table) => table.Line is { } line ? $"1px solid {page.Styles.Color(line)}" : null;
}
