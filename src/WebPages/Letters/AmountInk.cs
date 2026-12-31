using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>The small signs that can be seen in a picture of an amount. One that is lost would make another amount.</summary>
/// <param name="Points">On the line, between the figures: commas are among them.</param>
/// <param name="Commas">The points that go under the line: they are commas for sure.</param>
/// <param name="Dots">The points that are as wide as they are high, and stay on the line: they are no commas for sure.</param>
/// <param name="Colons">Two points, one above the other.</param>
/// <param name="Dashes">Wherever they are: before, between or after the figures.</param>
/// <param name="HasMinus">Before the figures.</param>
internal sealed record AmountInk(int Points, int Commas, int Dots, int Colons, int Dashes, bool HasMinus)
{
    /// <summary>For figures whose height is 1. Less is dust. In small letters, a point is only a few pixels.</summary>
    private const double LeastPiece = 0.01;

    /// <summary>In pixels.</summary>
    private const int LeastPixels = 3;

    /// <summary>Of the darkest ink. A blurred dash and the tail of a comma are pale, and only the second one has them; letters are apart in the first one.</summary>
    private const double Clear = 0.45, Faint = 0.25;

    /// <param name="part">In Rgb24, with nothing but the amount.</param>
    /// <returns>Null when nothing can be seen.</returns>
    public static AmountInk? Read(PixelImage part)
    {
        var behind = MainShade.Of(part.Pixels.Span, 16);
        var counts = new int[256];
        for (var y = 0; y < part.Height; y++)
            for (var x = 0; x < part.Width; x++) counts[(int)part.At(x, y).Apart(behind)]++;
        var full = Figures.Percentile(counts, 0.98);
        return (See(Clear), See(Faint)) switch
        {
            (null, var faint) => faint,
            (var clear, null) => clear,
            var (clear, faint) => clear.With(faint)
        };

        AmountInk? See(double least)
        {
            var ink = new Bits(part.Width, part.Height);
            for (var y = 0; y < part.Height; y++)
                for (var x = 0; x < part.Width; x++) ink[x, y] = part.At(x, y).Apart(behind) > least * full;
            return Of(ink);
        }
    }

    /// <summary>All that was seen in one or the other.</summary>
    private AmountInk With(AmountInk faint)
    {
        var colons = Math.Max(Colons, faint.Colons);
        return new(Math.Max(Points + Colons, faint.Points + faint.Colons) - colons, Math.Max(Commas, faint.Commas), faint.Dots, colons,
            Math.Max(Dashes, faint.Dashes), HasMinus || faint.HasMinus);
    }

    private static AmountInk? Of(Bits ink)
    {
        var all = new Blobs(ink).All.ToArray();
        if (all.Length == 0) return null;
        // The foot of the figures: a comma goes under it.
        var tallest = all.MaxBy(p => p.Height)!;
        var (top, high) = (tallest.Y, (double)tallest.Height);
        var pieces = all.Where(b => b.Count >= Math.Max(LeastPixels, LeastPiece * high * high)).OrderBy(b => b.X).ToArray();
        if (pieces.Length == 0) return null;
        // The foot of a thin letter, cut from it, is flat: a point is not.
        var points = pieces.Where(p => p.Y > top + 0.55 * high && p.Height < 0.5 * high && p.Width < 0.42 * high && p.Height > 0.7 * p.Width).ToArray();
        var over = pieces.Where(p => p.Y > top + 0.1 * high && p.Y + p.Height < top + 0.7 * high && p.Height < 0.35 * high && p.Width < 0.35 * high).ToArray();
        var alone = points.Where(p => !over.Any(o => IsAbove(o, p))).ToArray();
        // The upper point of a colon may be a little wider than high.
        var dashes = pieces.Where(p => IsDash(p) && !points.Any(b => IsAbove(p, b))).ToArray();
        return new(alone.Length, alone.Count(IsComma), alone.Count(IsDot), points.Length - alone.Length, dashes.Length, dashes.Contains(pieces[0]));

        bool IsAbove(Blob o, Blob p) => o != p && o.Y < p.Y && Math.Abs(o.X + o.Width / 2.0 - p.X - p.Width / 2.0) < 0.15 * high;
        bool IsComma(Blob p) => p.Y + p.Height > top + 1.1 * high;
        bool IsDot(Blob p) => !IsComma(p) && p.Height <= 1.2 * p.Width;
        // Blurred, a short dash is nearly as high as it is wide.
        bool IsDash(Blob p) => p.Height < 0.25 * high && p.Width > 1.15 * p.Height && p.Y > top + 0.25 * high && p.Y + p.Height < top + 0.85 * high;
    }

    /// <summary>Whether a text has all of them, and no point that cannot be seen: the space between thousands may be read as one.</summary>
    public bool Agrees(string amount) => PointsOf(amount) == Points && amount.Count(c => c == ',') >= Commas
        && amount.Count(c => c == '.') >= Dots && amount.Count(c => c == ':') >= Colons
        && amount.Count(c => c == '-') == Dashes && amount.StartsWith('-') == HasMinus;

    public static int PointsOf(string amount) => amount.Count(c => c is ',' or '.');
}
