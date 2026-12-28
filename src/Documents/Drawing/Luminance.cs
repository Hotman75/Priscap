namespace PrinterApp.Documents.Drawing;

/// <summary>
/// The gray as light as a color: the relative luminance of sRGB (IEC 61966-2-1), Y = 0.2126 R + 0.7152 G +
/// 0.0722 B, computed on linear light and coded back. Weighting the coded values instead would print pure
/// blue almost black. A gray comes out unchanged, so black stays 0 and white stays 255.
/// </summary>
internal static class Luminance
{
    private const int One = 1 << 14;
    private static readonly int[] Red = Weighted(0.2126);
    private static readonly int[] Green = Weighted(0.7152);
    private static readonly int[] Blue = Weighted(0.0722);
    private static readonly byte[] Coded = [.. Enumerable.Range(0, One + 1).Select(y => Code((double)y / One))];

    public static byte Of(byte red, byte green, byte blue) =>
        red == green && green == blue ? red : Coded[(Red[red] + Green[green] + Blue[blue] + (1 << 9)) >> 10];

    /// <summary>10 more bits than <see cref="One"/>, dropped once the three parts are added.</summary>
    private static int[] Weighted(double weight) =>
        [.. Enumerable.Range(0, 256).Select(v => (int)Math.Round(Linear(v / 255.0) * weight * One * 1024))];

    private static double Linear(double coded) => coded <= 0.04045 ? coded / 12.92 : Math.Pow((coded + 0.055) / 1.055, 2.4);

    private static byte Code(double linear) =>
        (byte)Math.Round(255 * (linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055));
}
