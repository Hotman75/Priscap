using System.Text;

namespace PrinterApp.Export.Texts;

/// <summary>The words alone, a paragraph per line.</summary>
internal static class PlainTextFile
{
    public static void Write(IReadOnlyList<TextPage> pages, Stream output)
    {
        using var text = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true) { NewLine = "\r\n" };
        var isFirst = true;
        foreach (var page in pages.Where(p => p.Paragraphs.Count > 0))
        {
            if (!isFirst) text.WriteLine();
            isFirst = false;
            foreach (var paragraph in page.Paragraphs)
            {
                if (paragraph.Before > paragraph.LineHeight * 0.4) text.WriteLine();
                text.WriteLine(string.Join('\t', paragraph.Parts.Select(p => p.Text)));
            }
        }
    }
}
