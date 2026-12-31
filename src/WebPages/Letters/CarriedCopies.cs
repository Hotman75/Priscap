using PrinterApp.Imaging;
using PrinterApp.TextEdit;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Copies of a short text, one under the other, each between two ordinary words written at its size.
/// Reading does not look for a text in one or two figures alone: it does in a line of words.
/// </summary>
internal sealed class CarriedCopies
{
    /// <summary>In pixels, around the lines.</summary>
    private const int Space = 80;

    /// <summary>Of the size of the letters, between the text and the words around it.</summary>
    private const double Gap = 0.35;

    /// <summary>The height of a figure, for letters of one pixel.</summary>
    private const double FigureHeight = 0.72;

    /// <summary>Words that no reading mistakes for a figure.</summary>
    private const string Before = "Total", After = "net";

    /// <summary>How much larger each copy is.</summary>
    private static readonly double[] Zooms = [1.2, 1.11, 1.32];

    private readonly PixelImage _part;
    private readonly WordInk _ink;
    private readonly WebFont _font;
    private readonly Line[] _lines;

    /// <param name="part">In Rgb24.</param>
    /// <param name="ink">Of that part, at the scale of its pixels.</param>
    public CarriedCopies(PixelImage part, WordInk ink, WebFont font)
    {
        (_part, _ink, _font) = (part, ink, font);
        List<Line> lines = [];
        double width = 0, y = Space;
        foreach (var zoom in Zooms)
        {
            var size = ink.Box.Height * zoom / FigureHeight;
            using var letters = new Lettering(font.Regular, (float)size);
            var left = Space + letters.Measure(Before).Advance + size * Gap - ink.Box.X * zoom;
            var after = left + ink.Box.Right * zoom + size * Gap;
            lines.Add(new(zoom, size, left, y, after));
            width = Math.Max(width, after + letters.Measure(After).Advance + Space);
            y += part.Height * zoom;
        }
        (_lines, Width, Height) = ([.. lines], (int)Math.Ceiling(width), (int)Math.Ceiling(y) + Space);
    }

    public static int Count => Zooms.Length;

    public int Width { get; }

    public int Height { get; }

    /// <returns>The copy that is there. Null for one of the words around them.</returns>
    public int? CopyAt(double x, double y)
    {
        for (var i = 0; i < _lines.Length; i++)
        {
            var (zoom, _, left, top, _) = _lines[i];
            if (y >= top && y < top + _part.Height * zoom && x >= left + _ink.Box.X * zoom && x <= left + _ink.Box.Right * zoom) return i;
        }
        return null;
    }

    public PixelImage Draw(CancellationToken cancellation)
    {
        var picture = PixelImage.Create(Width, Height, PixelFormat.Rgb24);
        var pixels = picture.Pixels.Span;
        for (var i = 0; i < pixels.Length; i += 3) (pixels[i], pixels[i + 1], pixels[i + 2]) = ((byte)_ink.Behind.Red, (byte)_ink.Behind.Green, (byte)_ink.Behind.Blue);
        foreach (var line in _lines)
        {
            cancellation.ThrowIfCancellationRequested();
            // Only the text: what is around it may cover the words.
            var (left, right) = ((int)(line.Left + (_ink.Box.X - 1) * line.Zoom), (int)Math.Ceiling(line.Left + (_ink.Box.Right + 1) * line.Zoom));
            for (var y = 0; y < (int)(_part.Height * line.Zoom); y++)
            {
                var to = picture.Line((int)line.Top + y);
                for (var x = left; x < right; x++)
                    if ((x - line.Left) / line.Zoom is >= 0 and var across && across < _part.Width) PixelMix.Read(_part, across, y / line.Zoom, to.Slice(x * 3, 3));
            }
            using var letters = new Lettering(_font.Regular, (float)line.Size);
            var foot = line.Top + _ink.Box.Bottom * line.Zoom;
            Write(picture, letters, Before, Space, foot);
            Write(picture, letters, After, line.After, foot);
        }
        return picture;
    }

    private void Write(PixelImage picture, Lettering letters, string text, double x, double foot)
    {
        var mask = letters.Draw(text, picture.Width, picture.Height, (float)x, (float)foot);
        for (var y = Math.Max(0, (int)(foot - _ink.Box.Height * 3)); y < Math.Min(picture.Height, (int)(foot + _ink.Box.Height * 2)); y++)
        {
            var row = mask.Row(y);
            var line = picture.Line(y);
            for (var i = (int)x; i < picture.Width; i++)
            {
                if (row[i] <= 0) continue;
                for (var c = 0; c < 3; c++) line[i * 3 + c] = (byte)Math.Round(line[i * 3 + c] * (1 - row[i]) + (c == 0 ? _ink.Color.Red : c == 1 ? _ink.Color.Green : _ink.Color.Blue) * row[i]);
            }
        }
    }

    /// <param name="Left">Of the copy, as if all of the part was drawn.</param>
    /// <param name="After">Where the word after it begins.</param>
    private sealed record Line(double Zoom, double Size, double Left, double Top, double After);
}
