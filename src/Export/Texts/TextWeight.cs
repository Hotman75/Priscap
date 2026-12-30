namespace PrinterApp.Export.Texts;

/// <summary>Tells the bold letters of a page from the others by how thick their strokes are.</summary>
internal static class TextWeight
{
    /// <summary>
    /// Next to the usual strokes of the page, how thick those of bold letters are at least. Measured on ten families from 8 to 16 points:
    /// a regular word goes up to 1.15, and bold text starts at 1.21.
    /// </summary>
    private const double Bolder = 1.2;

    /// <summary>One or two short words do not say whether a line is bold.</summary>
    private const int LeastLetters = 4;

    /// <param name="lines">With their final sizes: a size measured a bit too small would make its letters look bold.</param>
    public static List<TextLine> Mark(List<TextLine> lines)
    {
        List<double> weights = [.. lines.SelectMany(l => l.Parts.Where(p => p.Stroke is not null).SelectMany(p => Enumerable.Repeat(p.Stroke!.Value / l.Size, p.Text.Length))).Order()];
        if (weights.Count == 0) return lines;
        var least = weights[weights.Count / 2] * Bolder;
        return lines.ConvertAll(l => l with { Parts = [.. l.Parts.Select(p => p with { IsBold = p.Stroke / l.Size >= least })] });
    }

    /// <returns>True when one line is bold and the other is not, as a heading and the text under it.</returns>
    public static bool Differ(TextLine one, TextLine other) =>
        one.IsBold != other.IsBold && Math.Min(one.Text.Count(char.IsLetterOrDigit), other.Text.Count(char.IsLetterOrDigit)) >= LeastLetters;
}
