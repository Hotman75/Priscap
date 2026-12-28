using PrinterApp.PrinterSim.Documents;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

internal static class ImageCompare
{
    public static void AssertSame(PixelImage expected, PixelImage actual)
    {
        Assert.Equal((expected.Width, expected.Height, expected.Channels), (actual.Width, actual.Height, actual.Channels));
        Assert.Equal(0, DifferentPixels(expected, actual));
    }

    public static void AssertSame(PixelImage expected, RasterPage actual) =>
        AssertSame(expected, new PixelImage(actual.Width, actual.Height, actual.BitsPerPixel / 8, actual.Pixels));

    public static int DifferentPixels(PixelImage a, PixelImage b)
    {
        var first = a.Pixels.Span;
        var second = b.Pixels.Span;
        var count = 0;
        for (var i = 0; i < first.Length; i += a.Channels)
        {
            if (!first.Slice(i, a.Channels).SequenceEqual(second.Slice(i, a.Channels))) count++;
        }
        return count;
    }

    /// <summary>For JPEG, which never gives back the same pixels.</summary>
    public static double MeanDifference(PixelImage a, PixelImage b)
    {
        Assert.Equal((a.Width, a.Height, a.Channels), (b.Width, b.Height, b.Channels));
        var first = a.Pixels.Span;
        var second = b.Pixels.Span;
        long sum = 0;
        for (var i = 0; i < first.Length; i++) sum += Math.Abs(first[i] - second[i]);
        return (double)sum / first.Length;
    }
}
