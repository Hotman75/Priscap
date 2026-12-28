using PrinterApp.Imaging.Ink;

namespace PrinterApp.Imaging.Tests;

/// <summary>The fast ways are compared with the obvious slow ones, on grids drawn at random.</summary>
public sealed class InkGridTests
{
    [Theory]
    [InlineData(1, 1, 15)]
    [InlineData(4, 30, 15)]
    [InlineData(31, 22, 5)]
    public void The_window_finds_the_smallest_and_the_largest(int width, int height, int size)
    {
        var cells = Random(width * height, 1);
        Assert.Equal(Slowly(Enumerable.Min), SlidingWindow.Smallest(cells, width, height, size));
        Assert.Equal(Slowly(Enumerable.Max), SlidingWindow.Largest(cells, width, height, size));

        byte[] Slowly(Func<IEnumerable<byte>, byte> pick) =>
            [.. Enumerable.Range(0, cells.Length).Select(i => pick(Around(i)))];

        IEnumerable<byte> Around(int i) =>
            from y in Enumerable.Range(i / width - size / 2, size)
            from x in Enumerable.Range(i % width - size / 2, size)
            where x >= 0 && x < width && y >= 0 && y < height
            select cells[y * width + x];
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void The_regrowth_goes_as_far_as_it_can(int seed)
    {
        const int Width = 40, Height = 30;
        var mask = Random(Width * Height, seed);
        var grown = Random(Width * Height, seed + 100).Select((value, i) => value > 250 ? mask[i] : (byte)0).ToArray();
        var expected = grown.ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            for (var i = 0; i < expected.Length; i++)
            {
                byte best = expected[i];
                if (i % Width > 0) best = Math.Max(best, expected[i - 1]);
                if (i % Width < Width - 1) best = Math.Max(best, expected[i + 1]);
                if (i >= Width) best = Math.Max(best, expected[i - Width]);
                if (i < expected.Length - Width) best = Math.Max(best, expected[i + Width]);
                best = Math.Min(best, mask[i]);
                changed |= best != expected[i];
                expected[i] = best;
            }
        }
        Regrowth.Under(mask, grown, Width, Height, TestContext.Current.CancellationToken);
        Assert.Equal(expected, grown);
    }

    private static byte[] Random(int count, int seed)
    {
        var cells = new byte[count];
#pragma warning disable CA5394 // Only a varied grid, the same at each run.
        new Random(seed).NextBytes(cells);
#pragma warning restore CA5394
        return cells;
    }
}
