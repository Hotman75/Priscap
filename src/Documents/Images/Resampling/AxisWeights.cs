using PrinterApp.Documents.Drawing;

namespace PrinterApp.Documents.Images.Resampling;

/// <summary>
/// For each output pixel, the source pixels it is made of along one direction. When the image shrinks the
/// kernel is widened as much: every source pixel counts, which is what prevents jagged lines and moiré.
/// </summary>
internal sealed class AxisWeights
{
    private readonly int _start;
    private readonly int _stride;
    private readonly int[] _first;
    private readonly int[] _count;
    private readonly float[] _weights;

    /// <summary>The center c of an output pixel falls at slope * c + offset in the source.</summary>
    public AxisWeights(PixelSpan output, double slope, double offset, int sourceLength)
    {
        var spread = Math.Max(1, Math.Abs(slope));
        var reach = spread * CubicKernel.Radius;
        _start = output.Start;
        _stride = (int)Math.Min(sourceLength, Math.Ceiling(2 * reach) + 1);
        (_first, _count) = (new int[output.Length], new int[output.Length]);
        _weights = new float[checked(output.Length * _stride)];
        for (var i = 0; i < output.Length; i++)
        {
            var center = Math.Clamp(slope * (_start + i + 0.5) + offset, 0, sourceLength);
            var first = Math.Max(0, (int)Math.Ceiling(center - reach - 0.5));
            var count = Math.Min(Math.Min(sourceLength - 1, (int)Math.Floor(center + reach - 0.5)) - first + 1, _stride);
            (_first[i], _count[i]) = (first, count);
            Fill(_weights.AsSpan(i * _stride, count), first, center, spread);
        }
    }

    public int First(int output) => _first[output - _start];

    public ReadOnlySpan<float> Of(int output) => _weights.AsSpan((output - _start) * _stride, _count[output - _start]);

    /// <summary>The source pixels needed for these output pixels.</summary>
    public PixelSpan Source(PixelSpan output)
    {
        var (start, end) = (int.MaxValue, 0);
        for (var i = output.Start; i < output.End; i++)
        {
            start = Math.Min(start, First(i));
            end = Math.Max(end, First(i) + Of(i).Length);
        }
        return new(start, end);
    }

    /// <summary>The sum is brought to 1, at the borders of the image as well: a flat color stays the same.</summary>
    private static void Fill(Span<float> weights, int first, double center, double spread)
    {
        double sum = 0;
        for (var i = 0; i < weights.Length; i++) sum += CubicKernel.Weight((first + i + 0.5 - center) / spread);
        for (var i = 0; i < weights.Length; i++) weights[i] = (float)(CubicKernel.Weight((first + i + 0.5 - center) / spread) / sum);
    }
}
