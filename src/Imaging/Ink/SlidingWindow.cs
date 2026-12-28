namespace PrinterApp.Imaging.Ink;

/// <summary>The smallest or largest value in a square around each cell. The outside of the grid does not count.</summary>
internal static class SlidingWindow
{
    public static byte[] Largest(byte[] cells, int width, int height, int size)
    {
        var inverted = Array.ConvertAll(cells, value => (byte)~value);
        return Array.ConvertAll(Smallest(inverted, width, height, size), value => (byte)~value);
    }

    /// <param name="size">The side of the square, odd.</param>
    public static byte[] Smallest(byte[] cells, int width, int height, int size)
    {
        var across = new byte[cells.Length];
        for (var y = 0; y < height; y++) Slide(cells, across, y * width, 1, width, size);
        var result = new byte[cells.Length];
        for (var x = 0; x < width; x++) Slide(across, result, x, width, height, size);
        return result;
    }

    /// <summary>Keeps the positions that can still be the smallest, in rising order of value.</summary>
    private static void Slide(byte[] from, byte[] to, int start, int step, int count, int size)
    {
        var reach = size / 2;
        var waiting = new int[count];
        var (first, end) = (0, 0);
        for (var i = 0; i < count + reach; i++)
        {
            if (i < count)
            {
                var value = from[start + i * step];
                while (end > first && from[start + waiting[end - 1] * step] >= value) end--;
                waiting[end++] = i;
            }
            var center = i - reach;
            if (center < 0) continue;
            while (waiting[first] < center - reach) first++;
            to[start + center * step] = from[start + waiting[first] * step];
        }
    }
}
