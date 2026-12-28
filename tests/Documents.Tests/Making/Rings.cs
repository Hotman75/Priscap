namespace PrinterApp.Documents.Tests.Making;

/// <summary>A zone plate: rings finer and finer, down to one pixel at the edges.</summary>
internal static class Rings
{
    public const int Size = 240;

    public static byte At(int x, int y, int size)
    {
        var (dx, dy) = (x + 0.5 - size / 2.0, y + 0.5 - size / 2.0);
        // 16 levels are enough, and take half the room once compressed.
        return (byte)(Math.Round(7.5 + 7.5 * Math.Cos(Math.PI * (dx * dx + dy * dy) / size)) * 17);
    }

    public static byte[] Gray()
    {
        var pixels = new byte[Size * Size];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = At(i % Size, i / Size, Size);
        return pixels;
    }
}
