using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Letters;

/// <summary>Chooses what an amount is among its readings: the one that looks the most like the ink, and that has all its signs.</summary>
internal sealed class AmountChooser(IReadOnlyList<WebFont> fonts)
{
    /// <summary>Two readings that agree by chance seldom do in two different pictures.</summary>
    private const int LeastReadings = 2;

    /// <summary>All the fonts are compared with one text only. Those that are the closest are enough for the others.</summary>
    private const int MostLooks = 8, RivalLooks = 3;

    /// <summary>In CSS pixels: how much the scan may have blurred the letters.</summary>
    private readonly FontTrials[] _trials = [.. new[] { 0, 0.3, 0.6 }.Select(b => new FontTrials(fonts, b, isKept: false))];

    public double LeastLikeness { get; init; } = 0.7;

    /// <summary>For letters that no known font has. Less is a sign that was not read.</summary>
    public double LeastUnknown { get; init; } = 0.5;

    /// <summary>Between two different amounts that were read.</summary>
    public double LeastLead { get; init; } = 0.03;

    /// <summary>Over an amount that differs by one sign and that nobody read, for an amount of one sign: in a longer one, each sign counts less.</summary>
    public double LeastSignLead { get; init; } = 0.05;

    /// <param name="part">In Rgb24, with nothing but the amount.</param>
    /// <param name="ink">Of that part.</param>
    /// <param name="readings">Without spaces. Empty for a copy that was not read.</param>
    /// <returns>Null when nothing is sure enough: an amount is never made up.</returns>
    public string? Choose(PixelImage part, WordInk ink, IReadOnlyList<string> readings, CancellationToken cancellation)
    {
        if (AmountInk.Read(part) is not { } signs) return null;
        Dictionary<string, int> votes = [];
        foreach (var reading in readings)
            foreach (var text in AmountGuess.From(reading).SelectMany(t => Complete(t, signs)).Distinct()) votes[text] = votes.GetValueOrDefault(text) + 1;

        var read = votes.Where(v => v.Value >= LeastReadings).OrderByDescending(v => v.Value).ToArray();
        if (read.Length > 0)
        {
            var looks = FindLooks(read[0].Key, ink, cancellation);
            var ranked = read.Select(v => (v.Key, v.Value, Best: Compare(v.Key, ink, looks, cancellation))).OrderByDescending(v => v.Best.Likeness).ToArray();
            var (chosen, count, best) = ranked[0];
            if (best.Likeness >= LeastLikeness)
            {
                if (ranked.Length > 1 && best.Likeness - ranked[1].Best.Likeness < LeastLead && ranked[1].Value >= count) return null;
                return Rivals(chosen, readings).Any(r => Compare(r, ink, looks, cancellation).Likeness > best.Likeness) || HasRival(best.Text, signs, ink, looks, cancellation) ? null : best.Text;
            }
        }
        // Letters that no known font has: only what is always read the same, and that is an amount as it is.
        if (readings.Distinct().ToArray() is not [{ Length: > 1 } same] || !AmountGuess.IsAmount(same) || !signs.Agrees(same)) return null;
        var closest = FindLooks(same, ink, cancellation);
        var other = Compare(same, ink, closest, cancellation);
        return other.Likeness >= LeastUnknown && !HasRival(other.Text, signs, ink, closest, cancellation) ? other.Text : null;
    }

    /// <summary>
    /// Whether an amount with one other figure, or one other sign, looks as much like the ink as the one that was read.
    /// It is not written instead: nobody read it.
    /// </summary>
    private bool HasRival(string amount, AmountInk signs, WordInk ink, IReadOnlyList<Look> looks, CancellationToken cancellation)
    {
        var closest = looks.OrderByDescending(l => Likeness(amount, ink, l)).Take(RivalLooks).ToArray();
        var least = closest.Max(l => Likeness(amount, ink, l)) - LeastSignLead / amount.Length;
        return Enumerable.Range(0, amount.Length).Where(i => char.IsAsciiDigit(amount[i]))
            .SelectMany(i => "0123456789".Where(f => f != amount[i]).Select(f => $"{amount[..i]}{f}{amount[(i + 1)..]}"))
            .Concat(AmountGuess.OtherSigns(amount, isColonSure: signs.Colons > 0 && signs.Colons == amount.Count(c => c == ':')))
            .Any(other =>
            {
                cancellation.ThrowIfCancellationRequested();
                return closest.Any(l => Likeness(other, ink, l) > least);
            });
    }

    /// <summary>What the ink may be instead: the letters that were read, or the same figures with one more point, or one less.</summary>
    private static IEnumerable<string> Rivals(string amount, IReadOnlyList<string> readings) =>
        readings.Where(r => r.Length > 0 && !AmountGuess.IsAmount(r)).Distinct()
            .Concat(AmountInk.PointsOf(amount) == 0 ? AmountGuess.WithPoint(amount) : [amount.Replace(",", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal)]);

    /// <summary>With the point that can be seen and was not read. A minus is never added: the picture alone says what it is.</summary>
    private static IEnumerable<string> Complete(string amount, AmountInk signs)
    {
        var missing = signs.Points - AmountInk.PointsOf(amount);
        return (missing == 1 ? AmountGuess.WithPoint(amount) : [amount]).Where(signs.Agrees);
    }

    /// <summary>The fonts, each with its style and its blur, that are the closest to the ink.</summary>
    private Look[] FindLooks(string amount, WordInk ink, CancellationToken cancellation)
    {
        List<Look> all = [];
        foreach (var text in AmountGuess.Spaced(amount, ink.Gaps))
            foreach (var trials in _trials)
            {
                cancellation.ThrowIfCancellationRequested();
                all.AddRange(trials.Of([Word(text, ink)]).Select(t => new Look(trials, t)));
            }
        return [.. all.OrderByDescending(l => l.Trial.Likeness).DistinctBy(l => (l.Trials, l.Trial.Font, l.Trial.IsBold, l.Trial.IsItalic)).Take(MostLooks)];
    }

    private static (string Text, double Likeness) Compare(string amount, WordInk ink, IReadOnlyList<Look> looks, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        return AmountGuess.Spaced(amount, ink.Gaps).Select(text => (text, looks.Select(l => Likeness(text, ink, l)).DefaultIfEmpty(double.NegativeInfinity).Max())).MaxBy(c => c.Item2);
    }

    private static double Likeness(string text, WordInk ink, Look look) => look.Trials.Likeness(Word(text, ink), look.Trial);

    private static SeenWord Word(string text, WordInk ink) => new(text, ink, null, ink.Box.Height, false, null);

    /// <param name="Trials">Those with its blur.</param>
    private sealed record Look(FontTrials Trials, FontTrial Trial);
}
