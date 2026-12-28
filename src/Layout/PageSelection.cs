using System.Globalization;

namespace PrinterApp.Layout;

public enum PageSelectionError
{
    None,

    /// <summary>Not page numbers and ranges.</summary>
    NotUnderstood,

    /// <summary>A page that the document does not have.</summary>
    NoSuchPage,

    /// <summary>The same pages asked so many times that it can only be a mistake.</summary>
    TooManyPages,
}

/// <summary>What the user types to choose pages: "1-3, 5, 8-". Pages print in the order asked, "3-1" backwards.</summary>
public static class PageSelection
{
    private const int MostPages = 100_000;
    private static readonly char[] Separators = [',', ';', ' '];
    private static readonly char[] Dashes = ['-', '\u2010', '\u2011', '\u2012', '\u2013', '\u2014', '\u2212'];

    /// <param name="text">Empty for the whole document.</param>
    /// <param name="pages">Page indexes, from zero. Empty after an error.</param>
    public static PageSelectionError Parse(string? text, int pageCount, out IReadOnlyList<int> pages)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCount);
        pages = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            pages = [.. Enumerable.Range(0, pageCount)];
            return PageSelectionError.None;
        }

        var parts = JoinRanges(text).Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return PageSelectionError.NotUnderstood;
        var chosen = new List<int>();
        foreach (var part in parts)
        {
            if (Range(part, pageCount) is not var (first, last)) return PageSelectionError.NotUnderstood;
            if (first < 1 || last < 1 || first > pageCount || last > pageCount) return PageSelectionError.NoSuchPage;
            if (chosen.Count + Math.Abs(last - first) + 1 > Math.Max(MostPages, pageCount)) return PageSelectionError.TooManyPages;
            var step = first <= last ? 1 : -1;
            for (var page = first; page != last + step; page += step) chosen.Add(page - 1);
        }
        pages = chosen;
        return PageSelectionError.None;
    }

    /// <summary>One kind of dash, without spaces around: "1 – 3" is a range, "1 3" is two pages.</summary>
    private static string JoinRanges(string text)
    {
        var dashed = string.Concat(text.Select(c => Dashes.Contains(c) ? '-' : char.IsWhiteSpace(c) ? ' ' : c));
        return string.Join('-', dashed.Split('-').Select((piece, i) => i == 0 ? piece.TrimEnd() : piece.Trim()));
    }

    private static (int First, int Last)? Range(string part, int pageCount)
    {
        var ends = part.Split('-');
        if (ends.Length > 2 || ends.All(e => e.Length == 0)) return null;
        var first = ends[0].Length == 0 ? 1 : Number(ends[0]);
        var last = ends.Length == 1 ? first : ends[1].Length == 0 ? pageCount : Number(ends[1]);
        // "8-" goes to the end: past the end, it is not a range that goes backwards.
        if (ends.Length == 2 && ends[1].Length == 0 && first > pageCount) last = first;
        return first is { } a && last is { } b ? (a, b) : null;
    }

    /// <summary>A number too large to hold is a page that does not exist, not a typing error.</summary>
    private static int? Number(string text) =>
        !text.All(char.IsAsciiDigit) ? null
        : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number
        : int.MaxValue;
}
