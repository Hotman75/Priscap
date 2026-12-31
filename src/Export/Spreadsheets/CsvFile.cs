using System.Globalization;
using System.Text;

namespace PrinterApp.Export.Spreadsheets;

/// <summary>One text for all the pages, for the programs that import data. Written as the spreadsheets of this computer expect it.</summary>
internal static class CsvFile
{
    public static void Write(IReadOnlyList<ReadPage> pages, CultureInfo culture, Stream output)
    {
        var mark = culture.NumberFormat.NumberDecimalSeparator;
        var between = SeparatorOf(culture);
        // With its mark at the start: without it, a spreadsheet takes the accents for something else.
        using var text = new StreamWriter(output, new UTF8Encoding(true), leaveOpen: true) { NewLine = "\r\n" };
        for (var i = 0; i < pages.Count; i++)
        {
            if (i > 0) text.WriteLine();
            foreach (var row in pages[i].Rows) text.WriteLine(string.Join(between, row.Select(c => c is null ? "" : Quote(ValueOf(c, mark), between))));
        }
    }

    /// <summary>Some countries with a point before the decimals have a semicolon here.</summary>
    private static char SeparatorOf(CultureInfo culture)
    {
        var mark = culture.NumberFormat.NumberDecimalSeparator;
        return culture.TextInfo.ListSeparator is [var sign and (',' or ';')] && mark != culture.TextInfo.ListSeparator ? sign : mark == "," ? ';' : ',';
    }

    /// <summary>A number goes without its currency nor the spaces between its thousands.</summary>
    private static string ValueOf(ReadCell cell, string mark)
    {
        if (cell.Number is not { } number) return IsFormula(cell.Text) ? $"'{cell.Text}" : cell.Text;
        var digits = (number.Look.IsPercentage ? number.Value * 100 : number.Value).ToString($"F{number.Look.Decimals}", CultureInfo.InvariantCulture).Replace(".", mark, StringComparison.Ordinal);
        return number.Look.IsPercentage ? $"{digits}%" : digits;
    }

    /// <summary>A spreadsheet would run it, and this text comes from a paper of anybody.</summary>
    private static bool IsFormula(string text) => text.FirstOrDefault(IsSeen) is '=' or '@' or '+' or '-' or '\uFF1D' or '\uFF20' or '\uFF0B' or '\uFF0D';

    private static bool IsSeen(char c) => !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format);

    private static string Quote(string value, char between) =>
        value.AsSpan().ContainsAny([between, '"', '\n', '\r']) ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
}
