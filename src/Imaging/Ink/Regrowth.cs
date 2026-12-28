namespace PrinterApp.Imaging.Ink;

/// <summary>
/// Spreads each value of a grid to its neighbors, as far as a mask allows: a morphological reconstruction,
/// in two sweeps and a queue for what they leave (Vincent, 1993).
/// </summary>
internal static class Regrowth
{
    public static void Under(byte[] mask, byte[] grown, int width, int height, CancellationToken cancellation)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * width + x;
                var best = grown[i];
                if (x > 0) best = Math.Max(best, grown[i - 1]);
                if (y > 0) best = Math.Max(best, grown[i - width]);
                grown[i] = Math.Min(best, mask[i]);
            }
        }
        cancellation.ThrowIfCancellationRequested();
        var waiting = new Queue<int>();
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = width - 1; x >= 0; x--)
            {
                var i = y * width + x;
                var best = grown[i];
                if (x < width - 1) best = Math.Max(best, grown[i + 1]);
                if (y < height - 1) best = Math.Max(best, grown[i + width]);
                var value = grown[i] = Math.Min(best, mask[i]);
                if ((x < width - 1 && CanGrow(i + 1, value)) || (y < height - 1 && CanGrow(i + width, value))) waiting.Enqueue(i);
            }
        }
        for (var turn = 1; waiting.TryDequeue(out var i); turn++)
        {
            if (turn % 1_000_000 == 0) cancellation.ThrowIfCancellationRequested();
            var x = i % width;
            if (x > 0) Grow(i - 1, grown[i]);
            if (x < width - 1) Grow(i + 1, grown[i]);
            if (i >= width) Grow(i - width, grown[i]);
            if (i < grown.Length - width) Grow(i + width, grown[i]);
        }

        bool CanGrow(int i, byte value) => grown[i] < value && grown[i] < mask[i];

        void Grow(int i, byte value)
        {
            if (!CanGrow(i, value)) return;
            grown[i] = Math.Min(value, mask[i]);
            waiting.Enqueue(i);
        }
    }
}
