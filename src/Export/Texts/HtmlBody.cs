using System.Globalization;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>The part of a web page that shows a text. Written so that it is right in HTML and in XHTML.</summary>
internal static class HtmlBody
{
    public const string Namespace = "http://www.w3.org/1999/xhtml";

    public const string Style =
        "table{border-collapse:collapse;margin:1em 0}td{border:1px solid;padding:.3em .6em;text-align:start;vertical-align:top}";

    public static void Write(XmlWriter x, IReadOnlyList<TextBlock> blocks)
    {
        x.WriteStartElement("body", Namespace);
        for (var i = 0; i < blocks.Count; i++) WriteBlock(x, blocks[i], HeadingId(i));
        x.WriteFullEndElement();
    }

    /// <summary>What a link to a heading names.</summary>
    /// <param name="block">Its place among the blocks.</param>
    public static string HeadingId(int block) => string.Create(CultureInfo.InvariantCulture, $"h{block + 1}");

    private static void WriteBlock(XmlWriter x, TextBlock block, string id)
    {
        switch (block)
        {
            case TextHeading heading:
                Start(x, string.Create(CultureInfo.InvariantCulture, $"h{heading.Level}"), block);
                x.WriteAttributeString("id", id);
                x.WriteString(OfficeFile.Clean(heading.Text));
                break;
            case TextPassage passage:
                Start(x, "p", block);
                WriteText(x, passage.Text, passage.IsBold);
                break;
            case TextList list:
                Start(x, list.IsNumbered ? "ol" : "ul", block);
                WriteItems(x, list);
                break;
            case TextTable table:
                Start(x, "table", block);
                WriteRows(x, table);
                break;
        }
        x.WriteFullEndElement();
    }

    private static void WriteText(XmlWriter x, string text, bool isBold)
    {
        if (isBold) x.WriteStartElement("strong", Namespace);
        x.WriteString(OfficeFile.Clean(text));
        if (isBold) x.WriteEndElement();
    }

    private static void Start(XmlWriter x, string name, TextBlock block)
    {
        x.WriteStartElement(name, Namespace);
        if (block.IsRightToLeft) x.WriteAttributeString("dir", "rtl");
    }

    private static void WriteItems(XmlWriter x, TextList list)
    {
        var expected = 1;
        foreach (var item in list.Items)
        {
            x.WriteStartElement("li", Namespace);
            if (item.Number is { } number)
            {
                if (number != expected) x.WriteAttributeString("value", number.ToString(CultureInfo.InvariantCulture));
                expected = number + 1;
            }
            WriteText(x, item.Rest, item.IsBold);
            x.WriteFullEndElement();
        }
    }

    private static void WriteRows(XmlWriter x, TextTable table)
    {
        x.WriteStartElement("tbody", Namespace);
        foreach (var row in table.Rows)
        {
            x.WriteStartElement("tr", Namespace);
            foreach (var cell in row)
            {
                x.WriteStartElement("td", Namespace);
                WriteText(x, cell.Text, cell.IsBold);
                x.WriteFullEndElement();
            }
            x.WriteFullEndElement();
        }
        x.WriteFullEndElement();
    }
}
