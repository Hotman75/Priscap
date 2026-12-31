namespace PrinterApp.WebPages.Pixels;

/// <summary>Pixels that touch each other by a side.</summary>
/// <param name="Label">What names it among the others.</param>
/// <param name="Count">Of its pixels.</param>
/// <param name="First">Where its highest line starts, from the left of the picture.</param>
internal sealed record Blob(int Label, int X, int Y, int Width, int Height, int Count, int First)
{
    public Box Box => new(X, Y, Width, Height);
}

/// <summary>Sorts the pixels of a picture into separate pieces.</summary>
internal sealed class Blobs
{
    private readonly int[] _labels;
    private readonly int _width;
    private readonly Dictionary<int, Blob> _byLabel;

    public Blobs(Bits bits)
    {
        _width = bits.Width;
        _labels = new int[bits.Width * bits.Height];
        // The label that each one was found to be the same as. Zero is for the empty pixels.
        List<int> same = [0];
        for (var y = 0; y < bits.Height; y++)
        {
            for (var x = 0; x < bits.Width; x++)
            {
                if (!bits[x, y]) continue;
                var above = y > 0 ? _labels[(y - 1) * _width + x] : 0;
                var before = x > 0 ? _labels[y * _width + x - 1] : 0;
                if (above == 0 && before == 0)
                {
                    same.Add(same.Count);
                    _labels[y * _width + x] = same.Count - 1;
                    continue;
                }
                _labels[y * _width + x] = Math.Max(above, before);
                if (above != 0 && before != 0 && above != before) Join(same, above, before);
            }
        }
        All = Gather(same, bits.Height);
        _byLabel = All.ToDictionary(b => b.Label);
    }

    /// <summary>From the top to the bottom.</summary>
    public IReadOnlyList<Blob> All { get; }

    /// <param name="piece">Of the same picture, some of its pixels being gone.</param>
    public Blob Under(Blob piece) => _byLabel[_labels[piece.Y * _width + piece.First]];

    /// <summary>Those with a pixel in that place.</summary>
    public IReadOnlyList<Blob> Under(Box place)
    {
        HashSet<int> labels = [];
        for (var y = Math.Max(0, (int)place.Y); y < Math.Min(_labels.Length / _width, place.Bottom); y++)
            for (var x = Math.Max(0, (int)place.X); x < Math.Min(_width, place.Right); x++) labels.Add(_labels[y * _width + x]);
        return [.. labels.Where(l => l != 0).Select(l => _byLabel[l])];
    }

    /// <param name="x">From the left of the blob.</param>
    /// <param name="y">From its top.</param>
    public bool Has(Blob blob, int x, int y) => _labels[(blob.Y + y) * _width + blob.X + x] == blob.Label;

    /// <summary>The blob with all that it goes around, as a picture of its size.</summary>
    public Bits Whole(Blob blob)
    {
        var whole = new Bits(blob.Width, blob.Height);
        for (var y = 0; y < blob.Height; y++)
            for (var x = 0; x < blob.Width; x++) whole[x, y] = true;
        var next = new Stack<(int X, int Y)>();
        for (var x = 0; x < blob.Width; x++)
        {
            Empty(x, 0);
            Empty(x, blob.Height - 1);
        }
        for (var y = 0; y < blob.Height; y++)
        {
            Empty(0, y);
            Empty(blob.Width - 1, y);
        }
        while (next.TryPop(out var at))
        {
            Empty(at.X - 1, at.Y);
            Empty(at.X + 1, at.Y);
            Empty(at.X, at.Y - 1);
            Empty(at.X, at.Y + 1);
        }
        return whole;

        void Empty(int x, int y)
        {
            if (x < 0 || y < 0 || x >= blob.Width || y >= blob.Height || !whole[x, y] || Has(blob, x, y)) return;
            whole[x, y] = false;
            next.Push((x, y));
        }
    }

    private Blob[] Gather(List<int> same, int height)
    {
        var places = new (int Left, int Top, int Right, int Bottom, int Count, int First)[same.Count];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                ref var label = ref _labels[y * _width + x];
                if (label == 0) continue;
                label = Root(same, label);
                ref var place = ref places[label];
                place = place.Count == 0 ? (x, y, x, y, 1, x) : (Math.Min(place.Left, x), place.Top, Math.Max(place.Right, x), y, place.Count + 1, place.First);
            }
        }
        return [.. places.Select((p, i) => new Blob(i, p.Left, p.Top, p.Right - p.Left + 1, p.Bottom - p.Top + 1, p.Count, p.First)).Where(b => b.Count > 0)];
    }

    private static void Join(List<int> same, int one, int other)
    {
        (one, other) = (Root(same, one), Root(same, other));
        same[Math.Max(one, other)] = Math.Min(one, other);
    }

    private static int Root(List<int> same, int label)
    {
        while (same[label] != label) label = same[label] = same[same[label]];
        return label;
    }
}
