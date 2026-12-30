using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PrinterApp.Export.Texts;

/// <summary>Text with the few signs of Markdown (CommonMark, and the tables of GitHub).</summary>
internal static partial class MarkdownFile
{
    public static void Write(IReadOnlyList<TextBlock> blocks, Stream output)
    {
        using var text = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true) { NewLine = "\r\n" };
        for (var i = 0; i < blocks.Count; i++)
        {
            if (i > 0) text.WriteLine();
            switch (blocks[i])
            {
                case TextHeading heading: text.WriteLine($"{new string('#', heading.Level)} {Escape(heading.Text)}"); break;
                case TextPassage passage: text.WriteLine(EscapeStart(Escape(passage.Text))); break;
                case TextList list: WriteList(text, list); break;
                case TextTable table: WriteTable(text, table); break;
            }
        }
    }

    /// <summary>Markdown reads the number of the first item only, and counts from there. Another sign after the number starts another list.</summary>
    private static void WriteList(StreamWriter text, TextList list)
    {
        var sign = '.';
        for (var i = 0; i < list.Items.Count; i++)
        {
            var item = list.Items[i];
            if (i > 0 && item.Number is not null && item.Number != list.Items[i - 1].Number + 1)
            {
                sign = sign == '.' ? ')' : '.';
                text.WriteLine();
            }
            var bullet = item.Number is { } number ? number.ToString(CultureInfo.InvariantCulture) + sign : "-";
            text.WriteLine($"{bullet} {EscapeStart(Escape(item.Rest))}");
        }
    }

    /// <summary>The first row is the head of the table: Markdown has no table without one.</summary>
    private static void WriteTable(StreamWriter text, TextTable table)
    {
        for (var i = 0; i < table.Rows.Count; i++)
        {
            text.WriteLine($"| {string.Join(" | ", table.Rows[i].Select(c => Escape(c).Replace("|", "\\|", StringComparison.Ordinal)))} |");
            if (i == 0) text.WriteLine($"|{string.Concat(table.Rows[i].Select(_ => " --- |"))}");
        }
    }

    /// <summary>Keeps the signs of the page from being taken for those of Markdown, and leaves the harmless ones alone.</summary>
    private static string Escape(string text) => Signs().Replace(text, @"\$0");

    private static string EscapeStart(string text) => Starts().Replace(text, @"$1\$2", 1);

    /// <summary>An underscore inside a word, as in an address, is harmless.</summary>
    [GeneratedRegex(@"[\\`*\[\]<~]|(?<![\p{L}\p{N}])_|_(?![\p{L}\p{N}])|&(?=#?\w+;)|(?<=\s)#(?=#*\s*$)")]
    private static partial Regex Signs();

    /// <summary>What a line starts with, when Markdown would read a heading, a quote, a list or a rule.</summary>
    [GeneratedRegex(@"^(|\d{1,9}(?=[.)](?:\s|$)))(#(?=#{0,5}(?:\s|$))|>|[-+](?=\s|$)|-(?=[-\s]+$)|(?<=\d)[.)])")]
    private static partial Regex Starts();
}
