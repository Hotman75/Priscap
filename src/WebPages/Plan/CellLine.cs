using PrinterApp.WebPages.Letters;

namespace PrinterApp.WebPages.Plan;

/// <summary>A line of text in a cell.</summary>
/// <param name="Pieces">From its start to its end. What stands between two of them is too wide for a space.</param>
/// <param name="GoesOn">Whether the next line is there for want of room only, as in a paragraph.</param>
internal sealed record CellLine(Box Box, IReadOnlyList<string> Pieces, bool GoesOn = false)
{
    public string Text => string.Join(' ', Pieces);

    /// <param name="texts">All those of the cell, in any order.</param>
    public static IReadOnlyList<CellLine> Of(Box cell, IReadOnlyList<Segment> texts)
    {
        List<List<Segment>> lines = [];
        foreach (var text in texts.OrderBy(t => t.Box.MiddleY))
        {
            if (lines.Count > 0 && IsSameLine(Box.Around(lines[^1].Select(t => t.Box)), text.Box)) lines[^1].Add(text);
            else lines.Add([text]);
        }
        Segment[][] sorted = [.. lines.Select(l => l.OrderBy(t => t.Box.X).ToArray())];
        Box[] boxes = [.. sorted.Select(l => Box.Around(l.Select(t => t.Box)))];
        if (boxes.Length == 0) return [];
        var margin = Math.Max(0, Math.Min(boxes.Min(b => b.X) - cell.X, cell.Right - boxes.Max(b => b.Right)));
        return [.. sorted.Select((line, i) => new CellLine(boxes[i], [.. line.Select(t => t.MarkedText)],
            i + 1 < sorted.Length && boxes[i].Width + sorted[i + 1][0].Words[0].Box.Width + line[0].Look.Size * 0.25 > cell.Width - 2 * margin))];
    }

    /// <summary>A sign is much smaller than the letters around it: the higher of the two tells.</summary>
    private static bool IsSameLine(Box line, Box text) => Math.Abs(line.MiddleY - text.MiddleY) < 0.5 * Math.Max(line.Height, text.Height);
}
