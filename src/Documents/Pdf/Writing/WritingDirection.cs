using System.Text;

namespace PrinterApp.Documents.Pdf.Writing;

internal static class WritingDirection
{
    /// <summary>The blocks of Unicode kept for Hebrew, Arabic and the other writings that go that way.</summary>
    private static readonly (int First, int Last)[] _blocks =
        [(0x0590, 0x08FF), (0xFB1D, 0xFDFF), (0xFE70, 0xFEFC), (0x10800, 0x10FFF), (0x1E800, 0x1EFFF)];

    /// <summary>The first letter tells. Numbers go from left to right in every language.</summary>
    public static bool IsRightToLeft(string word) =>
        word.EnumerateRunes().Where(Rune.IsLetter).Select(r => r.Value).Take(1).Any(v => _blocks.Any(b => v >= b.First && v <= b.Last));

    /// <summary>
    /// The signs of a word that goes from right to left, as they follow each other on the paper from its left. A file
    /// holds them so, and readers put them back in order. The numbers inside of it keep their own direction.
    /// </summary>
    public static IEnumerable<Rune> AsSeen(string word)
    {
        List<Rune> signs = [.. word.EnumerateRunes().Reverse()];
        for (var at = 0; at < signs.Count; at++)
        {
            var count = signs.Skip(at).TakeWhile(Rune.IsDigit).Count();
            signs.Reverse(at, count);
            at += count;
        }
        return signs;
    }
}
