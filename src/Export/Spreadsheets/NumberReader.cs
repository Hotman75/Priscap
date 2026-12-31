using System.Globalization;
using System.Text.RegularExpressions;

namespace PrinterApp.Export.Spreadsheets;

/// <summary>Tells the numbers from the texts that only look like one. What could be read in two ways stays a text: a wrong amount is worse than none.</summary>
/// <param name="mark">What stands before the decimals in the document. Null when nothing tells.</param>
internal sealed partial class NumberReader(char? mark)
{
    /// <summary>A spreadsheet forgets the digits after these.</summary>
    private const int MostDigits = 15;

    /// <summary>In days. Above it, "84.00" is neither a day nor an hour.</summary>
    private const int LongestMonth = 32;

    public static NumberReader For(IEnumerable<string> texts) => new(FindMark(texts));

    /// <summary>Whether it is written as a number is, even one that could be read in two ways.</summary>
    public static bool IsLikeNumber(string text) => Split(text) is not null;

    public CellNumber? Read(string text)
    {
        if (Split(text) is not { } parts) return null;
        var (whole, decimals, isGrouped) = (parts.Digits, "", false);
        var marks = whole.Where(c => c is ',' or '.').ToArray();
        if (marks.Length > 0)
        {
            var last = marks[^1];
            var isDecimal = Certain(whole) is { } certain ? certain == last : mark is { } known ? known == last : (bool?)null;
            if (isDecimal is null) return null;
            if (isDecimal.Value)
            {
                // "2.1" among amounts with commas: the number of a chapter, or an hour.
                if (mark is { } usual && usual != last || marks.Count(c => c == last) > 1) return null;
                var at = whole.LastIndexOf(last);
                (whole, decimals) = (whole[..at], whole[(at + 1)..]);
            }
            else if (mark == last) return null;
        }
        var groups = whole.Split(' ', ',', '.', '\'', '’');
        if (groups.Length > 1)
        {
            // One sign only between the groups, of three digits but for the first.
            if (whole.Where(c => !char.IsAsciiDigit(c)).Distinct().Count() > 1) return null;
            if (groups[0].Length is 0 or > 3 || groups.Skip(1).Any(g => g.Length != 3)) return null;
            // Without money nor decimals, it is as well the address of a machine, or a phone.
            if (groups.Length > 2 && whole.Contains('.') && decimals.Length == 0 && !parts.IsMoney) return null;
            (whole, isGrouped) = (string.Concat(groups), true);
        }
        // A phone, a reference or a code: its zeros matter.
        if (whole.Length > 1 && whole[0] == '0' || whole.Length + decimals.Length > MostDigits) return null;
        if (!decimal.TryParse(decimals.Length > 0 ? $"{whole}.{decimals}" : whole, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)) return null;
        if (parts.IsNegative) value = -value;
        return new(parts.IsPercentage ? value / 100 : value, new(decimals.Length, isGrouped, parts.Before, parts.After, parts.IsPercentage));
    }

    /// <summary>The mark that all the amounts use, among those that leave no doubt. Null when two of them do not agree.</summary>
    private static char? FindMark(IEnumerable<string> texts)
    {
        var marks = texts.Select(MarkOf).OfType<char>().Distinct().ToArray();
        return marks.Length == 1 ? marks[0] : null;
    }

    /// <summary>Null for what may be an hour, a day, a phone, an address or the number of a chapter: they have dots everywhere.</summary>
    private static char? MarkOf(string text)
    {
        if (Split(text) is not { } parts || Certain(parts.Digits) is not { } mark || new NumberReader(null).Read(text) is not { } number) return null;
        var hasBoth = parts.Digits.Contains(',') && parts.Digits.Contains('.');
        return parts.IsPercentage || parts.IsMoney || hasBoth || number.Look.Decimals == 2 && Math.Abs(number.Value) > LongestMonth ? mark : null;
    }

    /// <summary>The mark before the decimals. Null for "1,250", which is not the same number everywhere, and without decimals.</summary>
    private static char? Certain(string digits)
    {
        var last = digits.LastIndexOfAny([',', '.']);
        if (last < 0) return null;
        var (sign, other) = (digits[last], digits[last] == ',' ? '.' : ',');
        if (digits.IndexOf(sign) != last) return digits.Contains(other) ? null : other;
        if (digits.IndexOfAny([other, ' ', '\'', '’']) is var before and >= 0 && before < last) return sign;
        return digits.Length - last - 1 != 3 || last == 0 || digits[0] == '0' || last > 3 ? sign : null;
    }

    private static Parts? Split(string text)
    {
        var plain = Spaces().Replace(text, " ").Trim();
        if (Shape().Match(plain) is not { Success: true } match) return null;
        var (before, after) = (match.Groups["before"].Value, match.Groups["after"].Value);
        if (before.Trim().Length > 0 && after.Trim().Length > 0) return null;
        if (match.Groups["first"].Length > 0 && match.Groups["second"].Length > 0) return null;
        var isPercentage = after.Trim() == "%";
        return new(match.Groups["digits"].Value, match.Groups["first"].Length + match.Groups["second"].Length > 0,
            before.Trim().Length > 0 ? before : "", isPercentage ? "" : after, isPercentage);
    }

    private readonly record struct Parts(string Digits, bool IsNegative, string Before, string After, bool IsPercentage)
    {
        public bool IsMoney => Before.Length > 0 || After.Length > 0;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?<first>[-–−]?) ?(?<before>(?:[€$£¥]|EUR|USD|GBP|CHF|CAD) ?|)(?<second>[-–−]?) ?(?<digits>[0-9](?:[0-9 ,.'’]*[0-9])?)(?<after> ?(?:[€$£¥%]|EUR|USD|GBP|CHF|CAD)|)$")]
    private static partial Regex Shape();
}
