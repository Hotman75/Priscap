namespace PrinterApp.Raster.Tests;

/// <summary>Short ways to write documents in both formats.</summary>
internal static class Pages
{
    public const int PwgHeader = 1796, PwgStart = 4, UrfHeader = 32, UrfStart = 12;

    public static PwgPageHeader Pwg(int width, int height, RasterColorSpace colorSpace = RasterColorSpace.Sgray) => new()
    {
        Width = width, Height = height, ColorSpace = colorSpace,
        HorizontalResolution = 300, VerticalResolution = 300, PageWidth = 595, PageHeight = 841,
    };

    public static UrfPageHeader Urf(int width, int height, RasterColorSpace colorSpace = RasterColorSpace.Sgray) =>
        new() { Width = width, Height = height, ColorSpace = colorSpace, Resolution = 300 };

    /// <summary>One page, by bands of the given number of lines.</summary>
    public static byte[] Write(PwgPageHeader page, ReadOnlySpan<byte> pixels, int band = int.MaxValue)
    {
        using var output = new MemoryStream();
        var writer = new PwgRasterWriter(output, totalPages: 1);
        writer.BeginPage(page);
        WriteBands(writer, pixels, page.BytesPerLine, band);
        return output.ToArray();
    }

    public static byte[] Write(UrfPageHeader page, ReadOnlySpan<byte> pixels, int band = int.MaxValue)
    {
        using var output = new MemoryStream();
        var writer = new UrfWriter(output, totalPages: 1);
        writer.BeginPage(page);
        WriteBands(writer, pixels, page.BytesPerLine, band);
        return output.ToArray();
    }

    /// <summary>What follows the headers.</summary>
    public static byte[] PwgBitmap(int width, int height, RasterColorSpace colorSpace, ReadOnlySpan<byte> pixels) =>
        Write(Pwg(width, height, colorSpace), pixels)[(PwgStart + PwgHeader)..];

    public static byte[] UrfBitmap(int width, int height, RasterColorSpace colorSpace, ReadOnlySpan<byte> pixels) =>
        Write(Urf(width, height, colorSpace), pixels)[(UrfStart + UrfHeader)..];

    public static byte[] Noise(int length, int seed)
    {
        var noise = new byte[length];
        new Random(seed).NextBytes(noise);
        return noise;
    }

    /// <summary>Few values, so that short runs, copies and equal lines all happen.</summary>
    public static byte[] Patches(int length, int seed)
    {
        var random = new Random(seed);
        var pixels = new byte[length];
        for (var i = 0; i < length;)
        {
            var end = Math.Min(length, i + random.Next(1, 400));
            var value = random.Next(3) switch { 0 => 0, 1 => 128, _ => 255 };
            for (; i < end; i++) pixels[i] = (byte)value;
        }
        return pixels;
    }

    private static void WriteBands(RasterWriter writer, ReadOnlySpan<byte> pixels, int stride, int band)
    {
        while (!pixels.IsEmpty)
        {
            var length = (int)Math.Min((long)band * stride, pixels.Length);
            writer.WriteLines(pixels[..length], TestContext.Current.CancellationToken);
            pixels = pixels[length..];
        }
        writer.EndPage();
        writer.Finish();
    }
}
