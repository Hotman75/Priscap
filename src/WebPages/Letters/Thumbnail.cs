using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>A word brought to a common size, so that it can be compared with another.</summary>
internal sealed class Thumbnail
{
    private const int Width = 72, Height = 24;

    private readonly float[] _values;

    /// <param name="ink">From 0 to 1, cut close to the word.</param>
    public Thumbnail(float[] ink, int width, int height)
    {
        _values = AreaResampler.Resize(ink, width, height, Width, Height);
        Density = _values.Average();
        for (var i = 0; i < _values.Length; i++) _values[i] -= (float)Density;
        var length = MathF.Sqrt(_values.Sum(v => v * v));
        for (var i = 0; length > 0 && i < _values.Length; i++) _values[i] /= length;
    }

    /// <summary>The part of it that is ink.</summary>
    public double Density { get; }

    /// <returns>1 for the same drawing, whatever its contrast.</returns>
    public double Likeness(Thumbnail other)
    {
        var sum = 0f;
        for (var i = 0; i < _values.Length; i++) sum += _values[i] * other._values[i];
        return sum;
    }
}
