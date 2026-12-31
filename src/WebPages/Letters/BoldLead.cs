using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>Finds the bold words that open a line, such as a "Note:", when the rest of it is not bold.</summary>
internal sealed class BoldLead(FontTrials trials)
{
    /// <summary>In words. More are a sentence that happens to have a colon.</summary>
    private const int Longest = 5;

    /// <summary>In letters: fewer do not show how thick they are.</summary>
    private const int LeastLetters = 3;

    /// <summary>How much more bold the first words must look than the others: a poor scan makes all of them thicker.</summary>
    private const double Margin = 0.06;

    /// <param name="look">Of the whole line, as if it had only one.</param>
    /// <returns>How many words it takes. Zero when there is none.</returns>
    public int Count(Segment segment, FontTrial look)
    {
        var words = segment.Words;
        var end = words.Take(Math.Min(Longest, words.Count - 1)).ToList().FindIndex(w => w.Text.EndsWith(':'));
        if (end < 0) return 0;
        // In French, the colon stands alone.
        SeenWord[] lead = [.. words.Take(end + 1).Where(HasLetters)], rest = [.. words.Skip(end + 1).Where(HasLetters)];
        if (lead.Length == 0 || rest.Length == 0 || lead.Sum(w => w.Drawn.Count(char.IsLetter)) < LeastLetters) return 0;
        var (first, others) = (Boldness(lead, look), Boldness(rest, look));
        return first > 0 && others < Margin / 2 && first - others > Margin && IsWide(lead, rest, look) ? end + 1 : 0;
    }

    /// <summary>Bold letters are wider: with those of the font, the first words have the size of the others.</summary>
    private bool IsWide(SeenWord[] lead, SeenWord[] rest, FontTrial look)
    {
        var (bold, plain) = (look with { IsBold = true }, look with { IsBold = false });
        if (trials.SizeOf(rest, plain) is not { } size || trials.SizeOf(lead, bold) is not { } asBold || trials.SizeOf(lead, plain) is not { } asPlain) return false;
        return Math.Abs(Math.Log(asBold / size)) < Math.Abs(Math.Log(asPlain / size));
    }

    /// <returns>Above zero when the words look more like bold ones.</returns>
    private double Boldness(SeenWord[] words, FontTrial look) =>
        Figures.Median(words.OrderByDescending(w => w.Drawn.Length).Take(4).Select(w => trials.Likeness(w, look with { IsBold = true }) - trials.Likeness(w, look with { IsBold = false })));

    private static bool HasLetters(SeenWord word) => word.Drawn.Any(char.IsLetter);
}
