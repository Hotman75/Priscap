using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>Looks at each word of a sheet, and finds the zone it stands in.</summary>
internal static class WordFinder
{
    /// <summary>What cannot be seen is left out: the back of the sheet is sometimes read through the paper.</summary>
    public static IReadOnlyList<SeenWord> See(Sheet sheet, IReadOnlyList<SheetWord> words, IReadOnlyList<Shape> shapes, CancellationToken cancellation)
    {
        var zones = ShapeFinder.WithInner(shapes).Where(s => s is not (Rule or Photo { IsUnread: true })).OrderBy(s => s.Box.Area).ToArray();
        Box[] unread = [.. shapes.OfType<Photo>().Where(p => p.IsUnread).Select(p => p.Box), .. shapes.OfType<Grid>().SelectMany(g => g.Unread)];
        var seen = new SeenWord?[words.Count];
        Parallel.For(0, words.Count, new() { CancellationToken = cancellation }, i =>
        {
            var word = words[i];
            if (WordInk.Read(sheet.Picture, word.Box, sheet.Scale, isCrossed: unread.Any(u => u.Touches(word.Box, -1))) is { } ink)
                seen[i] = new(word.Text, ink, ZoneOf(ink.Box), word.Box.Height, word.IsFollowedBySpace, word.Dot) { ReadAgainIn = word.ReadAgainIn };
        });
        return [.. seen.OfType<SeenWord>()];

        object? ZoneOf(Box box)
        {
            var zone = zones.FirstOrDefault(z => z.Box.HoldsMiddleOf(box));
            return zone is Grid grid ? new CellZone(grid, grid.Rows.Count(r => r < box.MiddleY), grid.Columns.Count(c => c < box.MiddleX)) : zone;
        }
    }
}
