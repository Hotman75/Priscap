using System.Xml.Linq;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Writes the lines that stand alone.</summary>
internal sealed class DividerWriter(PageContext page)
{
    /// <summary>In CSS pixels. Closer, a line goes up to the edge of its column.</summary>
    private const double Close = 24;

    public XElement Write(Divider divider, Reach reach, double? above)
    {
        if (divider.Box.Height > divider.Box.Width) return WriteUpright(divider, above);
        var (before, after) = (divider.Box.X - reach.Start, reach.End - divider.Box.Right);
        var isShort = Math.Max(before, after) > Close;
        return Element.Void("hr", page.Styles.Class("divider",
            ("margin", isShort && Math.Abs(before - after) < Close ? "0 auto" : "0"),
            ("margin-top", Element.Pixels(above)),
            ("margin-inline-start", isShort && before > Close && Math.Abs(before - after) >= Close ? "auto" : null),
            ("max-width", isShort ? Element.Pixels(divider.Box.Width) : null),
            ("border", "0"),
            ("border-top", Line(divider, "solid"))));
    }

    /// <summary>Between two texts of a line: it takes the room that they leave.</summary>
    public XElement WriteLeader(Divider divider) => Element.Of("span", page.Styles.Class("leader",
        ("flex", "1"), ("min-width", "16px"), ("border-bottom", Line(divider, "dotted"))));

    private XElement WriteUpright(Divider divider, double? above) => Element.Of("div", page.Styles.Class("upright",
        ("margin-top", Element.Pixels(above)), ("height", Element.Pixels(divider.Box.Height)), ("border-inline-start", Line(divider, "solid"))));

    private string Line(Divider divider, string kind) => $"{Element.Pixels(divider.Thickness)} {kind} {page.Styles.Color(divider.Line)}";
}
