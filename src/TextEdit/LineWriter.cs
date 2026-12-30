using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>Takes a word off its line, moves what stands around it, and writes the new one.</summary>
internal sealed class LineWriter(PixelImage page, SeenLine line, FontMatch font)
{
    private const float Inked = 0.4f;

    private readonly LineStrip _strip = line.Strip;
    private readonly InkBox _old = line.Target.Box;

    public (PixelImage Picture, PixelRectangle Place, bool Fits) Write(string text)
    {
        using var letters = new Lettering(font.Typeface, font.Size);
        var (start, baseline, strength) = FindPlace(letters);
        var end = FindEnd();
        var (side, begin) = FindSide();
        var longer = FindShift(letters, text, begin, end);
        // What stands before the word goes back, and what follows it goes on.
        var back = side switch { LineSide.End => longer, LineSide.Middle => longer / 2, _ => 0 };
        var shift = longer - back;
        start -= back;
        var (first, last) = (begin - back, end + shift);
        var ink = text.Length == 0 ? default : letters.Measure(text).Ink;
        var written = (int)Math.Ceiling(start + ink.Right) + 2;

        var (from, to) = (Math.Max(0, Math.Min(Math.Min(begin, first), (int)(start + ink.Left)) - 3), Math.Min(_strip.Width, Math.Max(Math.Max(end, last), written) + 3));
        var word = text.Length == 0 ? null : letters.Draw(text, to - from, _strip.Height, start - from, baseline);

        var place = Bound(from, to);
        var picture = Copy(place);
        for (var x = from; x < to; x++)
        {
            for (var y = 0; y < _strip.Height; y++)
            {
                var row = _strip.RowOf(x, y);
                if (row < 0 || row >= page.Height) continue;
                var level = Behind(x, y, (begin, end), back, shift);
                if (word is not null)
                {
                    var part = Math.Min(1, word[x - from, y] * strength);
                    level = (Mix(level.R, line.Color.R, part), Mix(level.G, line.Color.G, part), Mix(level.B, line.Color.B, part));
                }
                Put(picture, x - place.X, row - place.Y, level);
            }
        }
        return (picture, place, FitsBefore(begin, first) && Fits(end, Math.Max(last, written - 2)));
    }

    /// <summary>The page without the word: the rest of the line as it was, elsewhere on it, and plain paper where nothing is left.</summary>
    private (float R, float G, float B) Behind(int x, int y, (int Begin, int End) inked, int back, int shift)
    {
        // Above and below the line stand its neighbors, and the frame of a table.
        var isOnLine = y >= line.Rows.Top && y < line.Rows.Bottom;
        if (!isOnLine) return _strip.At(x, y);
        var (before, after) = (x + back, x - shift);
        if (before >= inked.Begin - 3 && before < _old.Left - 3) return Moved(before);
        if (after > _old.Right + 1 && after < inked.End + 2) return Moved(after);
        return x >= inked.Begin - 3 && x < inked.End + 2 ? _strip.PaperAt(x) : _strip.At(x, y);

        (float R, float G, float B) Moved(int source)
        {
            var (p, from, to) = (_strip.At(source, y), _strip.PaperAt(source), _strip.PaperAt(x));
            return (p.R - from.R + to.R, p.G - from.G + to.G, p.B - from.B + to.B);
        }
    }

    /// <summary>Lays the old word over itself: the new one starts from the same place, with as much ink.</summary>
    private (double Start, double Baseline, float Strength) FindPlace(Lettering letters)
    {
        var seen = line.Target;
        var ink = letters.Measure(seen.Text).Ink;
        var baselines = line.Words.Select(w => w.Box.Bottom - (double)letters.Measure(w.Text).Ink.Bottom).ToArray();
        var baseline = FontMatcher.Median(baselines);
        // Not on the line of its neighbors, as the number of a note.
        var own = seen.Box.Bottom - (double)ink.Bottom;
        if (Math.Abs(own - baseline) > font.Size * 0.12) baseline = own;
        var start = seen.Box.Left - (double)ink.Left;

        var (width, height) = (seen.Ink.Width, seen.Ink.Height);
        var (left, top) = (seen.Box.Left - SeenWord.Edge, seen.Box.Top - SeenWord.Edge);
        var (best, dx, dy, strength) = (double.MaxValue, 0.0, 0.0, 1f);
        for (var y = -2.0; y <= 2; y += 0.5)
        {
            for (var x = -3.0; x <= 3; x += 0.5)
            {
                var drawn = letters.Draw(seen.Text, width, height, start + x - left, baseline + y - top).Soften(0.6);
                var apart = 0.0;
                for (var row = 0; row < height; row++)
                {
                    var a = drawn.Row(row);
                    var b = seen.Ink.Row(row);
                    for (var i = 0; i < width; i++) apart += Math.Abs(a[i] - b[i]);
                }
                if (apart >= best) continue;
                (best, dx, dy, strength) = (apart, x, y, Math.Clamp(seen.Ink.Total / Math.Max(1, drawn.Total), 0.85f, 1.4f));
            }
        }
        return (start + dx, baseline + dy, strength);
    }

    /// <summary>Where the ink of the line stops: at a wide gap, as between two columns, or at the frame of a table.</summary>
    private int FindEnd()
    {
        var gap = (int)(1.3 * font.Size);
        var end = _old.Right;
        for (var x = _old.Right; x < _strip.Width && x - end <= gap; x++)
        {
            if (IsRule(x)) break;
            if (HasInk(x)) end = x + 1;
        }
        return end;
    }

    /// <summary>
    /// The side was told from the words that were read. If the ink goes on before them, a word was missed or dots lead to a
    /// price: the line is then left where it starts.
    /// </summary>
    private (LineSide Side, int Begin) FindSide()
    {
        if (line.Side == LineSide.Start) return (LineSide.Start, _old.Left);
        var begin = FindBegin();
        return begin < line.Begin - 0.5 * font.Size ? (LineSide.Start, _old.Left) : (line.Side, begin);
    }

    /// <summary>Where the ink of the line starts, after a wide gap or the frame of a table.</summary>
    private int FindBegin()
    {
        var gap = (int)(1.3 * font.Size);
        var begin = _old.Left;
        for (var x = _old.Left - 1; x >= 0 && begin - x <= gap; x--)
        {
            if (IsRule(x)) break;
            if (HasInk(x)) begin = x;
        }
        return begin;
    }

    /// <summary>How much longer the line gets.</summary>
    private int FindShift(Lettering letters, string text, int begin, int end)
    {
        if (text.Length == 0)
        {
            for (var x = _old.Right + 2; x < end; x++) if (HasInk(x)) return _old.Left - x;
            // The last word of its line: the space before it goes too.
            for (var x = _old.Left - 3; x >= begin; x--) if (HasInk(x)) return x + 1 - _old.Right;
            return 0;
        }
        var ((before, was), (after, now)) = (letters.Measure(line.Target.Text), letters.Measure(text));
        // The word was misread, or its font is not quite this one: its own ink is then the better measure.
        var isAsSeen = Math.Abs(was.Width / _old.Width - 1) < 0.06;
        return (int)Math.Round(isAsSeen ? after - before : now.Width - _old.Width);
    }

    private bool Fits(int end, int last)
    {
        if (last > _strip.Width - (int)(0.5 * font.Size)) return false;
        for (var x = end + 2; x < last + 0.25 * font.Size; x++) if (HasInk(Math.Min(x, _strip.Width - 1))) return false;
        return true;
    }

    private bool FitsBefore(int begin, int first)
    {
        if (first >= begin) return true;
        if (first < (int)(0.5 * font.Size)) return false;
        for (var x = begin - 3; x > first - 0.25 * font.Size; x--) if (HasInk(Math.Max(x, 0))) return false;
        return true;
    }

    private bool HasInk(int x)
    {
        for (var y = line.Rows.Top; y < line.Rows.Bottom; y++) if (line.Ink[x, y] > Inked) return true;
        return false;
    }

    private bool IsRule(int x)
    {
        var inked = 0;
        for (var y = 0; y < _strip.Height; y++) if (line.Ink[x, y] > Inked) inked++;
        return inked >= _strip.Height * 0.92;
    }

    private PixelRectangle Bound(int from, int to)
    {
        var (a, b) = (_strip.RowOf(from, 0), _strip.RowOf(to - 1, 0));
        var top = Math.Clamp(Math.Min(a, b), 0, page.Height - 1);
        var bottom = Math.Clamp(Math.Max(a, b) + _strip.Height, top + 1, page.Height);
        return new(from, top, to - from, bottom - top);
    }

    private PixelImage Copy(PixelRectangle place)
    {
        var size = page.Format == PixelFormat.Rgb24 ? 3 : 1;
        var picture = PixelImage.Create(place.Width, place.Height, page.Format);
        for (var y = 0; y < place.Height; y++) page.Line(place.Y + y).Slice(place.X * size, place.Width * size).CopyTo(picture.Line(y));
        return picture;
    }

    private static float Mix(float paper, float ink, float part) => paper + (ink - paper) * part;

    private static void Put(PixelImage picture, int x, int y, (float R, float G, float B) level)
    {
        var line = picture.Line(y);
        if (picture.Format == PixelFormat.Gray8) line[x] = Round(level.G);
        else (line[3 * x], line[3 * x + 1], line[3 * x + 2]) = (Round(level.R), Round(level.G), Round(level.B));

        static byte Round(float value) => (byte)Math.Clamp(MathF.Round(value), 0, 255);
    }
}
