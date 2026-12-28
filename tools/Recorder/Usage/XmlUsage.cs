using System.Xml;

namespace PrinterApp.Recorder.Usage;

/// <summary>Neutralises the usage data of an XML page. Everything else stays as received, spaces included.</summary>
internal static class XmlUsage
{
    private const string ByteOrderMark = "\u00EF\u00BB\u00BF";

    /// <param name="page">One character per byte.</param>
    /// <exception cref="XmlException">The page is damaged.</exception>
    public static string Neutralize(string page)
    {
        var start = page.StartsWith(ByteOrderMark, StringComparison.Ordinal) ? ByteOrderMark.Length : 0;
        var lines = LineStarts(page, start);
        var changes = new List<(int Position, string Old, string New)>();
        var open = new List<string>();
        using var reader = XmlFields.Open(new XmlTextReader(new StringReader(page[start..])));
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when !reader.IsEmptyElement:
                    open.Add(XmlFields.LocalName(reader.Name));
                    break;
                case XmlNodeType.EndElement:
                    open.RemoveAt(open.Count - 1);
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA:
                    var old = reader.Value.Trim();
                    var neutral = UsageRules.Neutral(open[0], open.Count > 1 ? open[^2] : "", open[^1], old);
                    if (neutral == old) break;
                    var position = page.IndexOf(old, lines[reader.LineNumber - 1] + reader.LinePosition - 1, StringComparison.Ordinal);
                    if (position < 0) throw new XmlException("A value is written in an unusual way.");
                    changes.Add((position, old, neutral));
                    break;
            }
        }
        changes.Reverse(); // from the end, so that the positions stay right
        return changes.Aggregate(page, (text, c) => string.Concat(text.AsSpan(0, c.Position), c.New, text.AsSpan(c.Position + c.Old.Length)));
    }

    private static List<int> LineStarts(string text, int start)
    {
        var lines = new List<int> { start };
        for (var i = start; i < text.Length; i++)
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))) lines.Add(i + 1);
        return lines;
    }
}
