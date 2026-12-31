using PrinterApp.Export.Texts;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>Chooses a font for the text of a page and another for its headings, then the size and the weight of each segment.</summary>
/// <param name="fonts">At least one.</param>
internal sealed class LookChooser(IReadOnlyList<WebFont> fonts, FontTrials trials)
{
    private const double Smallest = 5, Largest = 200;

    /// <summary>Compared with the usual size: from there on, the letters are those of a heading.</summary>
    private const double Large = 1.25, MaybeLarge = 1.12;

    /// <summary>Two sizes that are closer are the same one, measured twice.</summary>
    private const double SameSize = 1.13;

    /// <summary>How much more a text must look like bold, or leaning, letters than like others: a poor scan makes all of them thicker.</summary>
    private const double BoldMargin = 0.02, ItalicMargin = 0.05;

    /// <returns>The look of most of the text.</returns>
    public Look Choose(IReadOnlyList<Segment> segments, CancellationToken cancellation)
    {
        if (segments.Count == 0) return new(fonts[0], 14, false);
        var tried = new Tried[segments.Count];
        Parallel.For(0, segments.Count, new() { CancellationToken = cancellation }, i => tried[i] = Try(segments[i]));

        var usual = UsualSize(tried);
        WebFont?[] choices = [ChooseFont(tried.Where(t => t.Size <= usual * Large)), ChooseFont(tried.Where(t => t.Size > usual * Large))];
        var known = choices.OfType<WebFont>().DefaultIfEmpty(fonts[0]).Distinct().ToArray();
        var leads = new BoldLead(trials);
        foreach (var t in tried)
        {
            // A small text follows the usual font: a few letters could be of any.
            var own = t.Trials.Where(r => t.Size > usual * MaybeLarge ? known.Contains(r.Font) : r.Font == known[0])
                .MaxBy(r => r.Likeness - (r.IsBold ? BoldMargin : 0) - (r.IsItalic ? ItalicMargin : 0));
            t.Segment.Look = own is null ? new(known[0], t.Size, false) : new(own.Font, Math.Clamp(own.Size, Smallest, Largest), own.IsBold, own.IsItalic);
            if (own is not null) t.Segment.BoldWords = leads.Count(t.Segment, own);
        }
        return EvenOut(segments);
    }

    private Tried Try(Segment segment)
    {
        var all = trials.Of(segment.Words);
        // Without these letters in any font, their height still tells their size.
        var size = all.MaxBy(t => t.Likeness)?.Size ?? Figures.Median(segment.Words.Select(w => LetterSize.Of(w.Drawn, w.Ink.Box.Height).Size));
        return new(segment, all, Math.Clamp(size, Smallest, Largest));
    }

    /// <summary>Half of the text is smaller, half is larger.</summary>
    private static double UsualSize(IReadOnlyList<Tried> tried)
    {
        var half = tried.Sum(t => t.Segment.Length) / 2.0;
        var seen = 0;
        return tried.OrderBy(t => t.Size).First(t => (seen += t.Segment.Length) >= half).Size;
    }

    private WebFont? ChooseFont(IEnumerable<Tried> tried)
    {
        var known = tried.Where(t => t.Trials.Count > 0).ToArray();
        return known.Length == 0 ? null : fonts.MaxBy(f => known.Sum(t =>
            // A font without some letters is not the one.
            Math.Min(t.Segment.Length, 30) * t.Trials.Where(r => r.Font == f).Select(r => r.Likeness).DefaultIfEmpty(-2).Max()));
    }

    private static Look EvenOut(IReadOnlyList<Segment> segments)
    {
        List<List<Segment>> groups = [];
        foreach (var segment in segments.OrderBy(s => s.Look.Size))
        {
            if (groups.Count > 0 && segment.Look.Size < groups[^1][0].Look.Size * SameSize) groups[^1].Add(segment);
            else groups.Add([segment]);
        }
        foreach (var group in groups)
        {
            var size = Math.Round(group.Sum(s => s.Look.Size * s.Length) / group.Sum(s => s.Length) * 2) / 2;
            foreach (var segment in group) segment.Look = segment.Look with { Size = size };
        }
        var most = groups.MaxBy(g => g.Sum(s => s.Length))!;
        return new(segments.GroupBy(s => s.Look.Font).MaxBy(g => g.Count(s => s.Look.Size == most[0].Look.Size))!.Key, most[0].Look.Size, false);
    }

    /// <param name="Size">In CSS pixels.</param>
    private sealed record Tried(Segment Segment, IReadOnlyList<FontTrial> Trials, double Size);
}
