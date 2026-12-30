using PrinterApp.Documents;

namespace PrinterApp.Export.Texts;

/// <summary>Finds the paragraphs of a page from where its lines stand.</summary>
internal static class TextLayout
{
    /// <summary>The longest side that text editors take: 22 inches.</summary>
    private const double LongestSide = 1584;

    private const double LeastMargin = 18, UsualMargin = 56;

    /// <summary>Of the width of the text, left free after it: the letters of the editor may be wider than those of the page.</summary>
    private const double Room = 0.1;

    /// <summary>From one line to the next, for text of a size of one.</summary>
    private const double UsualPitch = 1.2;

    public static TextPage Of(IReadOnlyList<PageWord> words, PageSize page)
    {
        var scale = Math.Min(1, LongestSide / Math.Max(page.Width, page.Height));
        var size = new PageSize(page.Width * scale, page.Height * scale);
        var lines = TextWeight.Mark(SameSizes(TextRows.Of(TextLines.Of(words, size))));
        if (lines.Count == 0)
        {
            var margin = Math.Min(UsualMargin, Math.Min(size.Width, size.Height) / 8);
            return new(size.Width, size.Height, margin, margin, margin, margin, false, []);
        }

        var (lead, trail) = (Math.Max(0, lines.Min(l => l.Lead)), Math.Min(size.Width, lines.Max(l => l.Trail)));
        var room = Math.Clamp(size.Width - trail - LeastMargin, 0, Math.Max(size.Width * Room, (trail - lead) * Room));
        var pitch = FindPitch(lines);
        List<TextParagraph> paragraphs = [];
        List<TextLine> current = [];
        double? above = null;
        var top = 0.0;
        void Close()
        {
            var made = Make(current, lead, trail, room, pitch, above);
            if (above is null) top = Math.Max(0, current[0].Foot + made.Size * LetterSize.Below - made.LineHeight);
            paragraphs.Add(made);
            above = current[^1].Foot;
            current = [];
        }
        for (var i = 0; i < lines.Count; i++)
        {
            if (current.Count > 0 && StartsParagraph(current, lines[i], ColumnEnd(lines, i), pitch)) Close();
            current.Add(lines[i]);
        }
        Close();
        // Some room is left at the foot: the letters of the editor are not quite those of the page.
        return new(size.Width, size.Height, Math.Min(top, size.Height / 2), LeastMargin, lead, size.Width - trail - room, lines[0].IsRightToLeft, paragraphs);
    }

    /// <summary>Lines of the same text never measure quite the same: those close to the usual size get it.</summary>
    private static List<TextLine> SameSizes(List<TextLine> lines)
    {
        if (lines.Count == 0) return lines;
        var usual = Round(Median(lines.SelectMany(l => Enumerable.Repeat(l.Size, Math.Max(1, l.Text.Length / 10)))));
        return [.. lines.Select(l => l with { Size = Math.Abs(l.Size - usual) <= usual * 0.15 ? usual : Round(l.Size) })];

        static double Round(double size) => Math.Clamp(Math.Round(size * 2) / 2, 4, 400);
    }

    private static double FindPitch(List<TextLine> lines)
    {
        List<double> steps = [];
        for (var i = 1; i < lines.Count; i++)
        {
            var step = (lines[i].Foot - lines[i - 1].Foot) / lines[i].Size;
            if (lines[i].Size == lines[i - 1].Size && step is > 0.9 and < 2.2) steps.Add(step);
        }
        // The smaller half: the others may be the space between two paragraphs.
        steps.Sort();
        return steps.Count == 0 ? UsualPitch : steps[steps.Count / 3];
    }

    /// <summary>How far the lines around go: a line that stops before did not have to.</summary>
    private static double ColumnEnd(List<TextLine> lines, int at)
    {
        var column = lines[at - 1];
        return lines.Where(l => l.Lead < column.Trail && l.Trail > column.Lead && Math.Abs(l.Lead - column.Lead) < column.Size * 4).Max(l => l.Trail);
    }

    private static bool StartsParagraph(List<TextLine> current, TextLine next, double end, double pitch)
    {
        var last = current[^1];
        if (last.Parts.Count > 1 || next.Parts.Count > 1 || next.Size != last.Size || TextWeight.Differ(last, next)) return true;
        var step = next.Foot - last.Foot;
        if (step <= 0 || step > next.Size * pitch * 1.3) return true;
        if (IsListItem(next.Text)) return true;
        // The first word of the next line had room at the end of this one.
        if (last.Trail + next.Size * 0.4 + next.FirstWord < end - next.Size * 0.5) return true;
        // Only the first line of a paragraph may stand apart from the others.
        var shift = next.Lead - last.Lead;
        return shift > next.Size * 0.8 && !IsListItem(last.Text) || (current.Count > 1 && shift < -next.Size * 0.8);
    }

    /// <summary>A long dash starts what somebody says: a line of its own, but not an item.</summary>
    private static bool IsListItem(string text) => TextMarker.Of(text) is not null || text.StartsWith("— ", StringComparison.Ordinal);

    private static TextParagraph Make(List<TextLine> lines, double lead, double trail, double room, double pitch, double? above)
    {
        var first = lines[0];
        var height = lines.Count > 1 ? (lines[^1].Foot - first.Foot) / (lines.Count - 1) : first.Size * pitch;
        var before = above is { } foot ? Math.Max(0, first.Foot - foot - height) : 0;
        var place = new TextPlace(lines.Min(l => l.Lead), lines.Max(l => l.Trail), first.Foot, lines.Count);
        if (first.Parts.Count > 1) return new(first.Parts, first.Size, before, height, Math.Max(0, first.Lead - lead), 0, 0, TextSide.Start, first.IsRightToLeft, place);

        var text = first.Text;
        foreach (var line in lines.Skip(1)) text += TextLines.Between(text, line.Text) + line.Text;
        var rest = lines.Count > 1 ? lines.Skip(1).Min(l => l.Lead) : first.Lead;
        var side = lines.Count > 1 ? TextSide.Start : SideOf(first, lead, trail);
        return new([new(text, first.Lead) { IsBold = lines.All(l => l.IsBold) }], first.Size, before, height,
            side == TextSide.Start ? Even(rest - lead, first.Size) : 0, side == TextSide.Start ? Even(first.Lead - rest, first.Size) : 0, side == TextSide.Start ? 0 : room, side, first.IsRightToLeft, place);

        // A line never starts at quite the same place as the others.
        static double Even(double indent, double size) => Math.Abs(indent) < size * 0.5 ? 0 : indent;
    }

    private static TextSide SideOf(TextLine line, double lead, double trail)
    {
        var (before, after) = (line.Lead - lead, trail - line.Trail);
        if (before < line.Size * 2) return TextSide.Start;
        if (Math.Abs(before - after) < line.Size * 1.5) return TextSide.Center;
        return after < line.Size && before > (trail - lead) * 0.3 ? TextSide.End : TextSide.Start;
    }

    private static double Median(IEnumerable<double> values)
    {
        List<double> sorted = [.. values.Order()];
        return sorted[sorted.Count / 2];
    }
}
