namespace PrinterApp.PrinterSim.Imaging;

/// <summary>
/// The page on the glass: computed, hard to compress and the same at each run. It has gradients,
/// noise, flat colours, thin slanted lines, a corner mark, a line of text, and as many black squares
/// as its number.
/// </summary>
public static class TestPattern
{
    /// <summary>8.5 x 14 inches at 300 dpi: covers the glass and the feeder.</summary>
    public const int Width = 2550, Height = 4200, DotsPerInch = 300;

    public static (byte R, byte G, byte B) Pixel(int page, int x, int y)
    {
        if (x < 10 && y < 10) return (255, 0, 0); // shows a shift
        if (y is >= 150 and < 230 && IsInSquares(page, x)) return (0, 0, 0);
        if (TestLetters.Covers(x - 150, y - 400)) return (20, 20, 20);
        if (y is >= 700 and < 1100)
        {
            if (x is >= 150 and < 1350) return Gradient(x - 150, y - 700);
            if (x is >= 1500 and < 2100) return Noise(page, x, y);
        }
        if (y is >= 1300 and < 1550 && x is >= 150 and < 1350 && (x - 150) % 300 < 250) return Flat((x - 150) / 300);
        if (y is >= 1700 and < 3300 && x is >= 150 and < 2100 && (x * 3 + y) % 40 < 5) return ((byte)(x / 10), 0, (byte)(255 - x / 10));
        return (250, 248, 243);
    }

    private static bool IsInSquares(int page, int x) => x < 2430 && x >= 2350 - 120 * (page - 1) && (x - 2350 + 120 * page) % 120 < 80;

    private static (byte, byte, byte) Gradient(int x, int y) => ((byte)(x * 255 / 1199), (byte)(y * 255 / 399), (byte)(255 - x * 255 / 1199));

    private static (byte, byte, byte) Flat(int index) => index switch
    {
        0 => (220, 20, 20),
        1 => (20, 160, 40),
        2 => (20, 60, 200),
        _ => (0, 0, 0),
    };

    private static (byte, byte, byte) Noise(int page, int x, int y)
    {
        var hash = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(page * 83492791);
        hash = (hash ^ (hash >> 15)) * 0x85EBCA6B;
        hash = (hash ^ (hash >> 13)) * 0xC2B2AE35;
        hash ^= hash >> 16;
        return ((byte)hash, (byte)(hash >> 8), (byte)(hash >> 16));
    }
}
