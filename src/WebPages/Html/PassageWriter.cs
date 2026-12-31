using System.Xml.Linq;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

internal sealed class PassageWriter(PageContext page)
{
    /// <summary>In sizes of the letters. The style of the page has it.</summary>
    private const double UsualLine = 1.35;

    /// <param name="reach">Null when the text is alone in its place, that fits it.</param>
    /// <param name="above">What stays empty over it. Null for nothing.</param>
    public XElement Write(Passage passage, Reach? reach, double? above)
    {
        var level = page.HeadingLevel(passage);
        var line = passage.LineHeight / passage.Look.Size;
        var style = page.Styles.Class(level > 0 ? "title" : "text",
            ("margin-top", Element.Pixels(above)),
            ("margin-inline-start", reach?.IndentStyle),
            ("padding-inline-start", passage.Hanging > 0 ? Element.Pixels(passage.Hanging) : null),
            ("text-indent", passage.Hanging > 0 ? Element.Pixels(-passage.Hanging) : null),
            ("font-size", page.SizeOf(passage.Look)),
            ("font-family", page.FamilyOf(passage.Look)),
            ("color", page.ColorOf(passage.Color)),
            ("line-height", passage.Lines.Count > 1 && Math.Abs(line - UsualLine) > 0.06 ? Element.Number(line, "0.00") : null),
            ("font-style", passage.Look.IsItalic ? "italic" : null),
            ("text-align", reach is { } r ? AlignmentOf(passage.Box, r) : null),
            ("font-weight", (level > 0, passage.Look.IsBold) switch { (true, false) => "400", (false, true) => "700", _ => null }));
        return Element.Of(level > 0 ? $"h{level}" : "p", style, [.. WriteLines(passage)]);
    }

    public XElement Write(Listing list, Reach reach, double? above)
    {
        var first = list.Items[0];
        var style = page.Styles.Class("list",
            ("margin", "0"),
            ("margin-top", Element.Pixels(above)),
            ("padding-inline-start", Element.Pixels(Math.Max(first.Box.X - reach.Start, first.Look.Size))),
            ("font-size", page.SizeOf(first.Look)),
            ("font-family", page.FamilyOf(first.Look)),
            ("font-weight", first.Look.IsBold ? "700" : null),
            ("font-style", first.Look.IsItalic ? "italic" : null),
            ("line-height", Element.Number(Figures.Median(list.Items.Select(i => i.LineHeight / i.Look.Size)), "0.00")),
            ("color", page.ColorOf(first.Color)));
        return Element.Of("ul", style, [.. list.Items.Select((item, i) =>
            Element.Of("li", page.Styles.Class("item", ("margin-top", i == 0 ? null : Element.Pixels(Math.Max(0, item.Box.Y - list.Items[i - 1].Box.Bottom)))), [.. WriteLines(item with { Ends = [] })]))]);
    }

    /// <summary>On one line, for a label or a link.</summary>
    public static object[] WriteText(Passage passage) =>
        LeadOf(passage) is { Length: > 0 } lead ? [Element.Of("strong", null, lead), passage.Text[lead.Length..]] : [passage.Text];

    private static string LeadOf(Passage passage) => passage.Lines[0].StartsWith(passage.BoldLead, StringComparison.Ordinal) ? passage.BoldLead : "";

    /// <summary>A line that ends before the edge, as in an address, still does on a wider screen.</summary>
    private static IEnumerable<object> WriteLines(Passage passage)
    {
        var start = 0;
        var lead = LeadOf(passage);
        if (lead.Length > 0) yield return Element.Of("strong", null, lead);
        foreach (var end in passage.Ends)
        {
            yield return TextUpTo(end + 1) + " ";
            yield return Element.Void("br", null);
            start = end + 1;
        }
        yield return TextUpTo(passage.Lines.Count);

        string TextUpTo(int end)
        {
            var text = string.Join(' ', passage.Lines.Take(end).Skip(start));
            return start == 0 ? text[lead.Length..] : text;
        }
    }

    /// <returns>Null for a text that starts where it can.</returns>
    public static string? AlignmentOf(Box box, Reach reach)
    {
        var (before, after) = (box.X - reach.Start, reach.End - box.Right);
        return Math.Abs(before - after) < 8 && before > 24 ? "center" : after < 8 && before > 60 ? "end" : null;
    }
}
