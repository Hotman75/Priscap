using System.Text;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// What an amount, a time or a number may be, from how it was read. Reading takes the same signs for the same letters each time:
/// these are only guesses, for the ink to choose from.
/// </summary>
internal static class AmountGuess
{
    private const string Currencies = "€$£", Points = ",.";

    /// <summary>More of them would only be a text that is no amount.</summary>
    private const int Most = 200, Longest = 14, MostSpaces = 4, MostColons = 2;

    /// <summary>For figures of one pixel. The narrowest space, and what is left empty on both sides of a letter.</summary>
    private const double LeastSpace = 0.22;

    /// <summary>The texts that a reading may stand for, without spaces. Empty when it cannot be an amount.</summary>
    /// <param name="read">Without spaces.</param>
    public static IReadOnlyCollection<string> From(string read)
    {
        if (read.Length is 0 or > Longest) return [];
        HashSet<string> all = [];
        foreach (var text in WithPercent(read))
        {
            List<string> starts = [""];
            for (var i = 0; i < text.Length && starts.Count <= Most; i++) starts = [.. starts.SelectMany(s => Signs(text[i], i).Select(sign => s + sign))];
            if (starts.Count <= Most) all.UnionWith(starts.Where(IsAmount));
        }
        return all;
    }

    /// <summary>The same text with a sign that reading often drops.</summary>
    public static IEnumerable<string> WithPoint(string amount) =>
        from at in Enumerable.Range(1, Math.Max(0, amount.Length - 1))
        where char.IsAsciiDigit(amount[at - 1]) && char.IsAsciiDigit(amount[at])
        from point in Points
        select amount.Insert(at, point.ToString());

    /// <summary>The same amount with another sign between its figures, or with one more: they look much the same, and are not the same amount.</summary>
    /// <param name="isColonSure">Whether its two points were seen, one above the other: nothing else looks like them.</param>
    public static IEnumerable<string> OtherSigns(string amount, bool isColonSure)
    {
        for (var i = 0; i < amount.Length; i++)
            foreach (var sign in Alike(amount[i], isColonSure)) yield return $"{amount[..i]}{sign}{amount[(i + 1)..]}";
        for (var i = 0; i < amount.Length; i++)
        {
            if (!char.IsAsciiDigit(amount[i])) continue;
            if (i == 0 || amount[i - 1] is not ('-' or '+')) yield return amount.Insert(i, "-");
            if (i == 0 || !char.IsAsciiDigit(amount[i - 1])) continue;
            yield return amount.Insert(i, ":");
            yield return amount.Insert(i, "/");
        }
    }

    private static IEnumerable<char> Alike(char sign, bool isColonSure) => sign switch
    {
        ':' when isColonSure => [],
        ',' or '.' or ':' or '/' => ",.:/-".Where(s => s != sign),
        '-' => "+",
        '+' => "-",
        _ when Currencies.Contains(sign, StringComparison.Ordinal) => Currencies.Where(c => c != sign),
        _ => [],
    };

    /// <summary>The same amount with a space, or none, wherever one is usual and the ink leaves room for it. The first one has none.</summary>
    /// <param name="gaps">Between the letters of the ink, for a height of one, the widest first.</param>
    public static IEnumerable<string> Spaced(string amount, IReadOnlyList<double> gaps)
    {
        var most = gaps.Count(g => g >= LeastSpace);
        return most == 0 ? [amount] : Spaced(amount).Where(t => t.Count(c => c == '\u00A0') <= most);
    }

    private static List<string> Spaced(string amount)
    {
        if (amount.Length > Longest || Enumerable.Range(1, Math.Max(0, amount.Length - 1)).Count(i => MayFollowSpace(amount, i)) > MostSpaces) return [amount];
        List<string> all = [""];
        for (var i = 0; i < amount.Length; i++)
        {
            var isUsual = i > 0 && MayFollowSpace(amount, i);
            all = [.. all.SelectMany(a => isUsual ? new[] { a + amount[i], a + '\u00A0' + amount[i] } : [a + amount[i]])];
        }
        return all;
    }

    /// <summary>Whether a text is made of figures, and of the signs that go with them.</summary>
    public static bool IsAmount(string text)
    {
        if (!text.Any(char.IsAsciiDigit) || text.Count(c => c == ':') > MostColons) return false;
        for (var i = 0; i < text.Length; i++)
        {
            var (before, after) = (i > 0 ? text[i - 1] : ' ', i + 1 < text.Length ? text[i + 1] : ' ');
            var isRight = text[i] switch
            {
                >= '0' and <= '9' => true,
                ',' or '.' or '/' => char.IsAsciiDigit(before) && char.IsAsciiDigit(after),
                'h' or 'H' or ':' => char.IsAsciiDigit(before) && (after == ' ' || char.IsAsciiDigit(after)),
                '%' => char.IsAsciiDigit(before) && after == ' ',
                '-' or '+' => i == 0,
                'x' or '×' => i == 0,
                _ => Currencies.Contains(text[i], StringComparison.Ordinal) && (i == 0 || after == ' '),
            };
            if (!isRight) return false;
        }
        return true;
    }

    private static bool MayFollowSpace(string amount, int at)
    {
        var (before, here) = (amount[at - 1], amount[at]);
        if (Currencies.Contains(here, StringComparison.Ordinal) || Currencies.Contains(before, StringComparison.Ordinal)) return true;
        if (here is '%' or 'h' or 'H' or ':' || before is 'h' or 'H' or ':' or '-' or '+' or 'x' or '×') return true;
        // Between the thousands.
        var end = at;
        while (end < amount.Length && char.IsAsciiDigit(amount[end])) end++;
        return char.IsAsciiDigit(before) && end - at is 3 or 6 && !amount[..at].Any(c => Points.Contains(c, StringComparison.Ordinal));
    }

    private static IEnumerable<string> WithPercent(string read)
    {
        yield return read;
        // The bar of the sign between its two rings.
        if (read.Length > 3 && read[^2] == '/' && "0oO°".Contains(read[^1], StringComparison.Ordinal) && "0oO°".Contains(read[^3], StringComparison.Ordinal))
            yield return string.Concat(read.AsSpan(0, read.Length - 3), "%");
    }

    private static string Signs(char read, int at) => read switch
    {
        'O' or 'o' or 'Q' or 'D' => "0",
        'I' or 'l' or '|' or 'i' or '!' or '[' or ']' => "1",
        'S' or 's' => "5",
        'Z' or 'z' => "2",
        'C' or 'c' or 'E' or 'e' or 'G' => "€",
        'X' => "x",
        '\u2013' or '\u2014' or '\u2212' or '~' => "-",
        '\'' or '\u2019' or '`' or '·' => ",",
        ';' => ",:",
        _ => read.ToString(),
    };
}
