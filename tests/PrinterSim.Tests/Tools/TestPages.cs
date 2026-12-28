using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>Pages to print.</summary>
internal static class TestPages
{
    /// <summary>A small gray square.</summary>
    public static byte[] Small { get; } = PwgEncoder.Encode(new PixelImage(100, 100, 1, Enumerable.Repeat((byte)128, 100 * 100).ToArray()));

    /// <summary>Noise, runs around the limits of the encoding, and 300 equal lines.</summary>
    public static PixelImage Difficult(int seed, int channels = 1)
    {
        const int Width = 1031;
        var stride = Width * channels;
        var random = new Random(seed);
        var pixels = new List<byte>();
        for (var i = 0; i < 200; i++) pixels.AddRange(Noise(stride));
        pixels.AddRange(Enumerable.Repeat((byte)seed, 300 * stride));
        foreach (var length in new[] { 1, 2, 126, 127, 128, 129, 130, 255, 256, 257 })
        {
            byte[] pattern = [.. new byte[length * channels], .. Enumerable.Repeat((byte)255, channels), .. Noise(length * channels),
                .. Enumerable.Repeat((byte)7, length * channels)];
            for (var i = 0; i < stride; i++) pixels.Add(pattern[i % pattern.Length]);
        }
        return new(Width, pixels.Count / stride, channels, pixels.ToArray());

        byte[] Noise(int count)
        {
            var noise = new byte[count];
            random.NextBytes(noise);
            return noise;
        }
    }
}
