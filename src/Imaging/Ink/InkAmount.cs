namespace PrinterApp.Imaging.Ink;

/// <summary>
/// How far a pixel is from bare paper, from 0 to 255. Halfway between its strongest ink and the mean of the
/// three: a pale yellow still counts, and black stays above every pure color, so black text on yellow is seen.
/// </summary>
internal static class InkAmount
{
    public static byte Of(ReadOnlySpan<byte> pixel)
    {
        if (pixel.Length == 1) return (byte)(255 - pixel[0]);
        var strongest = 255 - Math.Min(pixel[0], Math.Min(pixel[1], pixel[2]));
        var sum = 3 * 255 - pixel[0] - pixel[1] - pixel[2];
        return (byte)((3 * strongest + sum + 3) / 6);
    }
}
