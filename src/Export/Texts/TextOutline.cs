namespace PrinterApp.Export.Texts;

/// <summary>Finds the headings, the lists and the tables of a text from the size and the place of its paragraphs.</summary>
internal static class TextOutline
{
    private const int LowestLevel = 3, LongestHeading = 150;

    /// <summary>Next to the usual letters, how large those of a heading are at least.</summary>
    private const double Larger = 1.15;

    /// <summary>Between two sizes that make the same level of heading. The same letters never measure quite the same.</summary>
    private const double SameLevel = 0.88;

    /// <summary>Holds the place of the empty space inside a line that is alone.</summary>
    private const char Gap = '\u2003';

    public static IReadOnlyList<TextBlock> Of(IReadOnlyList<TextPage> pages)
    {
        List<TextParagraph> all = [.. pages.SelectMany(p => p.Paragraphs)];
        var least = all.Count == 0 ? 0 : UsualSize(all) * Larger;
        HashSet<TextParagraph> bold = new(pages.SelectMany(p => BoldHeadings(p.Paragraphs)), ReferenceEqualityComparer.Instance);
        bool IsHeading(TextParagraph paragraph) => (paragraph.Size >= least || bold.Contains(paragraph)) && MayBeHeading(paragraph);
        var levels = FindLevels(all.Where(IsHeading));
        List<TextBlock> blocks = [];
        foreach (var page in pages) AddPage(blocks, page.Paragraphs, IsHeading, levels);
        return blocks;
    }

    private static void AddPage(List<TextBlock> blocks, IReadOnlyList<TextParagraph> paragraphs, Func<TextParagraph, bool> isHeading, List<double> levels)
    {
        for (var i = 0; i < paragraphs.Count;)
        {
            var first = paragraphs[i];
            var rows = paragraphs.Skip(i).TakeWhile(p => p.Parts.Count > 1).ToList();
            if (rows.Count > 1)
            {
                blocks.Add(new TextTable(CellsOf(rows), first.IsRightToLeft));
                i += rows.Count;
                continue;
            }
            i++;
            // Before the lists: "1. Introduction" in large letters is a heading.
            if (isHeading(first)) blocks.Add(new TextHeading(LevelOf(first.Size, levels), first.Parts[0].Text, first.IsRightToLeft));
            else if (rows.Count == 0 && TextMarker.Of(first.Parts[0].Text) is { } marker && !IsAlone(first, blocks, paragraphs.ElementAtOrDefault(i)))
                AddItem(blocks, marker with { IsBold = first.Parts[0].IsBold }, first.IsRightToLeft);
            else blocks.Add(new TextPassage(string.Join(Gap, first.Parts.Select(p => p.Text)), IsBold(first), first.IsRightToLeft));
        }
    }

    /// <summary>A line in bold letters, no larger than the others, is a heading when the text that it announces follows. Several of them together are a text in bold.</summary>
    private static IEnumerable<TextParagraph> BoldHeadings(IReadOnlyList<TextParagraph> paragraphs) =>
        paragraphs.Where((p, i) => IsBold(p) && p.Place.Lines == 1 && !".,;".Contains(p.Parts[0].Text[^1], StringComparison.Ordinal)
            && i + 1 < paragraphs.Count && !IsBold(paragraphs[i + 1])
            && !(i > 0 && IsBold(paragraphs[i - 1]) && paragraphs[i - 1].Size == p.Size));

    private static bool IsBold(TextParagraph paragraph) => paragraph.Parts.All(p => p.IsBold);

    /// <summary>A dash or a star with no other item around can be a minus or the call of a note: the text keeps it.</summary>
    private static bool IsAlone(TextParagraph paragraph, List<TextBlock> before, TextParagraph? next) =>
        paragraph.Parts[0].Text[0] is '-' or '*' && before.LastOrDefault() is not TextList { IsNumbered: false }
        && (next is null || TextMarker.Of(next.Parts[0].Text) is not { Number: null });

    /// <summary>A list goes on from one page to the next.</summary>
    private static void AddItem(List<TextBlock> blocks, TextMarker marker, bool isRightToLeft)
    {
        var isNumbered = marker.Number is not null;
        if (blocks.LastOrDefault() is TextList last && last.IsNumbered == isNumbered && last.IsRightToLeft == isRightToLeft)
            blocks[^1] = last with { Items = [.. last.Items, marker] };
        else blocks.Add(new TextList(isNumbered, [marker], isRightToLeft));
    }

    /// <returns>The size of the first heading of each level, the largest first.</returns>
    private static List<double> FindLevels(IEnumerable<TextParagraph> headings)
    {
        List<double> levels = [];
        foreach (var size in headings.Select(p => p.Size).OrderDescending())
            if (levels.Count == 0 || size < levels[^1] * SameLevel) levels.Add(size);
        return levels;
    }

    /// <summary>The one of most letters.</summary>
    private static double UsualSize(List<TextParagraph> paragraphs) =>
        paragraphs.GroupBy(p => p.Size).MaxBy(g => g.Sum(p => p.Parts.Sum(part => part.Text.Length)))!.Key;

    private static bool MayBeHeading(TextParagraph paragraph) =>
        paragraph.Parts.Count == 1 && paragraph.Parts[0].Text.Length <= LongestHeading && TextMarker.Of(paragraph.Parts[0].Text) is not { Number: null };

    private static int LevelOf(double size, List<double> levels) => Math.Min(LowestLevel, levels.FindIndex(l => size >= l * SameLevel) + 1);

    /// <summary>The fullest row gives the columns. The cells of the others go to the nearest one, in their order.</summary>
    private static List<IReadOnlyList<TextCell>> CellsOf(List<TextParagraph> rows)
    {
        var columns = rows.MaxBy(r => r.Parts.Count)!.Parts;
        return rows.ConvertAll<IReadOnlyList<TextCell>>(row =>
        {
            var cells = new TextCell[columns.Count];
            Array.Fill(cells, new(""));
            var from = 0;
            for (var i = 0; i < row.Parts.Count; i++)
            {
                // Those that follow need a column each.
                var last = columns.Count - (row.Parts.Count - i);
                var at = Enumerable.Range(from, last - from + 1).MinBy(c => Math.Abs(columns[c].At - row.Parts[i].At));
                cells[at] = new(row.Parts[i].Text, row.Parts[i].IsBold);
                from = at + 1;
            }
            return cells;
        });
    }
}
