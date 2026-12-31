namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds the small pieces that follow each other at even steps, on a level or an upright line.</summary>
/// <param name="longest">In fine pixels, between the middles of two pieces.</param>
/// <param name="least">How many pieces make a line.</param>
internal sealed class EvenSteps(double longest, int least)
{
    /// <summary>In fine pixels, between two steps of a line, and from a piece to the side of the one before.</summary>
    private const double Uneven = 2.5, OffLine = 1.6;

    /// <summary>In fine pixels.</summary>
    private const int Square = 16;

    /// <param name="pieces">In fine pixels.</param>
    public IEnumerable<List<Box>> Upright(IEnumerable<Box> pieces, CancellationToken cancellation) =>
        Level(pieces.Select(Turn), cancellation).Select(line => line.ConvertAll(Turn));

    /// <param name="pieces">In fine pixels.</param>
    public IEnumerable<List<Box>> Level(IEnumerable<Box> pieces, CancellationToken cancellation)
    {
        // By squares of a few pixels: a piece is only compared with those near it, however many there are in a printed grain.
        var squares = pieces.ToLookup(b => (X: (int)b.X / Square, Y: (int)b.Y / Square));
        HashSet<Box> used = [];
        foreach (var first in squares.SelectMany(s => s).OrderBy(b => b.X))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!used.Add(first)) continue;
            List<Box> line = [first];
            while (Next(line) is { } next)
            {
                line.Add(next);
                used.Add(next);
            }
            if (line.Count >= least) yield return line;
        }

        Box? Next(List<Box> line)
        {
            var last = line[^1];
            var (across, down) = ((int)last.X / Square, (int)last.Y / Square);
            double? step = line.Count > 1 ? last.MiddleX - line[^2].MiddleX : null;
            // The nearest one is wanted: the squares further on need not be looked at once one is found.
            for (var x = across; x <= across + (int)(longest / Square) + 1; x++)
            {
                Box? nearest = null;
                for (var y = down - 1; y <= down + 1; y++)
                {
                    foreach (var piece in squares[(x, y)])
                    {
                        var gap = piece.MiddleX - last.MiddleX;
                        if (gap <= 2 || gap >= longest || Math.Abs(piece.MiddleY - last.MiddleY) >= OffLine || (step is { } usual && Math.Abs(gap - usual) >= Uneven)) continue;
                        if (nearest is null || piece.X < nearest.Value.X) nearest = piece;
                    }
                }
                if (nearest is not null) return nearest;
            }
            return null;
        }
    }

    private static Box Turn(Box box) => new(box.Y, box.X, box.Height, box.Width);
}
