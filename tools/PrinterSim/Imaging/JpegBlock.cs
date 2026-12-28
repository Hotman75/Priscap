namespace PrinterApp.PrinterSim.Imaging;

/// <summary>Turns a block of 8 x 8 samples into its quantized coefficients, in zigzag order.</summary>
internal static class JpegBlock
{
    private const int Size = 8;
    private static readonly float[] Cosines = BuildCosines();

    /// <summary>The example tables scaled like most encoders do for a quality of 50 or more.</summary>
    public static byte[] Quantization(byte[] table, int quality) =>
        [.. table.Select(q => (byte)Math.Clamp((q * (200 - 2 * quality) + 50) / 100, 1, 255))];

    public static void Transform(ReadOnlySpan<float> samples, byte[] quantization, Span<int> coefficients)
    {
        Span<float> rows = stackalloc float[Size * Size];
        Span<float> both = stackalloc float[Size * Size];
        Multiply(samples, rows);
        Multiply(rows, both);
        for (var i = 0; i < coefficients.Length; i++)
        {
            var position = JpegTables.ZigZag[i];
            coefficients[i] = (int)MathF.Round(both[position] / quantization[position]);
        }
    }

    /// <summary>One dimension, with the result transposed: two calls give both dimensions, upright.</summary>
    private static void Multiply(ReadOnlySpan<float> source, Span<float> result)
    {
        for (var line = 0; line < Size; line++)
        {
            for (var frequency = 0; frequency < Size; frequency++)
            {
                var sum = 0f;
                for (var i = 0; i < Size; i++) sum += source[line * Size + i] * Cosines[frequency * Size + i];
                result[frequency * Size + line] = sum;
            }
        }
    }

    private static float[] BuildCosines()
    {
        var cosines = new float[Size * Size];
        for (var frequency = 0; frequency < Size; frequency++)
        {
            for (var i = 0; i < Size; i++)
                cosines[frequency * Size + i] = (float)(Math.Cos((2 * i + 1) * frequency * Math.PI / 16) * (frequency == 0 ? Math.Sqrt(0.125) : 0.5));
        }
        return cosines;
    }
}
