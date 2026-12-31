using PrinterApp.Export.Texts;
using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Plan;

/// <summary>Joins the lines that follow each other into paragraphs, and those with a dot into lists.</summary>
internal static class PassageBuilder
{
    /// <summary>In sizes of the letters, from a line to the next one.</summary>
    private const double Closest = 0.9, Farthest = 1.75;

    /// <summary>In sizes of the letters, for a line alone.</summary>
    private const double UsualLine = 1.35;

    /// <summary>In sizes of the letters.</summary>
    private const double DeepestIndent = 3;

    public static List<Block> Build(IReadOnlyList<Segment> segments, LineEnds ends)
    {
        List<List<Segment>> passages = [];
        foreach (var segment in segments.OrderBy(s => s.Foot))
        {
            if (passages.FindLast(p => Continues(p, segment)) is { } passage) passage.Add(segment);
            else passages.Add([segment]);
        }
        return JoinItems(passages.Select(p => Describe(p, ends)));
    }

    public static Passage Describe(IReadOnlyList<Segment> lines, LineEnds? ends = null)
    {
        var look = LookOf(lines[0]);
        var step = lines.Count > 1 ? Figures.Median(lines.Zip(lines.Skip(1), (a, b) => b.Foot - a.Foot)) : look.Size * UsualLine;
        step = Math.Max(step, look.Size * 1.1);
        // The middle of a line is a third of the size above the foot of its letters.
        var top = lines[0].Foot - look.Size * 0.33 - step / 2;
        var around = Box.Around(lines.Select(l => l.Box));
        return new(new(around.X, top, around.Width, step * lines.Count), [.. lines.Select(l => l.Text)], look, Shade.Median([.. lines.Select(l => l.Color)]), step, lines[0].Dot, ends?.Find(lines) ?? [])
        {
            BoldLead = lines[0].BoldLead,
            Hanging = lines.Count > 1 && Hangs(lines[0], lines[1]) ? Math.Max(0, lines[1].Box.X - lines[0].Box.X) : 0,
        };
    }

    /// <summary>The first words that are bold are written apart from the others.</summary>
    private static Look LookOf(Segment line) => line.BoldWords > 0 ? line.Look with { IsBold = false } : line.Look;

    private static bool Continues(List<Segment> passage, Segment line)
    {
        var last = passage[^1];
        var step = line.Foot - last.Foot;
        return line.Dot is null && line.BoldWords == 0 && TextMarker.Of(line.Text) is null
            && line.Look.Size == last.Look.Size && line.Look.IsBold == LookOf(last).IsBold && line.Look.IsItalic == last.Look.IsItalic && line.Color.Apart(last.Color) < 70
            && step > Closest * line.Look.Size && step < Farthest * line.Look.Size
            && (passage.Count == 1 || step < (last.Foot - passage[^2].Foot) * 1.15)
            && (Math.Abs(line.Box.X - passage[^1].Box.X) < 5 || passage.Count == 1 && (IsIndented(last, line) || Hangs(last, line)));
    }

    /// <summary>The first line of a paragraph may start farther than the others. It still goes up to the end.</summary>
    private static bool IsIndented(Segment first, Segment next) =>
        first.Box.X > next.Box.X && first.Box.X - next.Box.X < DeepestIndent * first.Look.Size && first.Box.Right > next.Box.Right - 5;

    /// <summary>The other lines of a numbered step often start under its text, not under its number.</summary>
    private static bool Hangs(Segment first, Segment next) =>
        first.Words.Count > 1 && TextMarker.Of(first.Text) is not null && Math.Abs(next.Box.X - first.Words[1].Box.X) < 5;

    private static List<Block> JoinItems(IEnumerable<Passage> passages)
    {
        List<Block> blocks = [];
        foreach (var passage in passages)
        {
            if (passage.Dot is not { } dot) blocks.Add(passage);
            else if (blocks.LastOrDefault() is Listing list && Math.Abs(list.Box.X - dot) < 6 && passage.Box.Y - list.Box.Bottom < passage.Look.Size)
                blocks[^1] = new Listing(Box.Around([list.Box, passage.Box]), [.. list.Items, passage]);
            else blocks.Add(new Listing(Box.Between(Math.Min(dot, passage.Box.X), passage.Box.Y, passage.Box.Right, passage.Box.Bottom), [passage]));
        }
        return blocks;
    }
}
