using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Letters;

/// <summary>A place with ink that nothing explains.</summary>
/// <param name="IsText">Whether it may be one: it stands alone, and it is not too large.</param>
internal sealed record Leftover(Box Box, bool IsText);

/// <summary>Finds what is left of the ink of a page once its words and its shapes are taken away. Its size does not matter: a signature is as large as it wants.</summary>
/// <param name="ink">Without that of the shapes, two pixels for each CSS pixel.</param>
/// <param name="known">The words of the page.</param>
internal sealed class LeftoverInk(Bits ink, Box[] known, CancellationToken cancellation)
{
    /// <summary>In CSS pixels. Lower is dust, or the sign of a list.</summary>
    private const double LeastHeight = 7;

    /// <summary>In CSS pixels. What is larger is not a text that was missed.</summary>
    private const double LargestHeight = 160, LargestWidth = 320;

    /// <summary>In CSS pixels: how far what touches a word must go out of it. Less is the end of a letter.</summary>
    private const double Outside = 10;

    /// <summary>In heights of a word, for the same.</summary>
    private const double OutsideWord = 0.6;

    /// <summary>In fine pixels.</summary>
    private const int LeastCount = 6;

    /// <summary>In CSS pixels: how far the box of a place goes into that of a word of the next line.</summary>
    private const double Overlap = 2;

    public List<Leftover> Find()
    {
        var whole = new Blobs(ink);
        var rest = ink.Copy();
        foreach (var word in known) ShapeEraser.Clear(rest, word, MarginOf(word));
        var shadow = new EdgeShadow(ink.Width, ink.Height);

        List<Leftover> found = [];
        List<Box> alone = [];
        HashSet<int> seen = [];
        foreach (var piece in new Blobs(rest).All.OrderBy(b => b.X))
        {
            cancellation.ThrowIfCancellationRequested();
            if (piece.Count < LeastCount) continue;
            var blob = whole.Under(piece);
            if (shadow.Is(whole, blob)) continue;
            var box = blob.Box.Halved();
            if (blob.Count == piece.Count)
            {
                if (box.Height <= LargestHeight && box.Width <= LargestWidth) alone.Add(box);
                else found.Add(new(box, false));
            }
            else if (GoesOut(piece.Box.Halved()) && seen.Add(blob.Label)) found.Add(new(box, false));
        }
        // What is inside of a picture is shown with it.
        found.AddRange(new LineGroups(alone, b => known.Any(k => k.Touches(b, -Overlap))).All
            .Where(g => g.Height >= LeastHeight && !found.Any(f => f.Box.Holds(g))).Select(g => new Leftover(g, true)));
        return found;
    }

    private bool GoesOut(Box piece)
    {
        if (piece.Height < LeastHeight) return false;
        var near = known.Where(k => k.Touches(piece, MarginOf(k) + 1)).Select(k => k.Height).DefaultIfEmpty(0).Max();
        return Math.Max(piece.Width, piece.Height) >= Math.Max(Outside, OutsideWord * near);
    }

    private static double MarginOf(Box word) => Math.Max(2, 0.2 * word.Height);
}
