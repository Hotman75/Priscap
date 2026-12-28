namespace PrinterApp.Documents.Drawing;

/// <summary>Consecutive pixels, the end excluded.</summary>
internal readonly record struct PixelSpan(int Start, int End)
{
    public int Length => Math.Max(0, End - Start);

    public PixelSpan And(PixelSpan other) => new(Math.Max(Start, other.Start), Math.Min(End, other.End));

    /// <summary>
    /// The pixels whose center c gives 0 &lt;= slope * c + offset &lt; limit. Judged on the center, two pages
    /// side by side share no pixel and leave none between them.
    /// </summary>
    public PixelSpan Where(double slope, double offset, double limit)
    {
        if (slope == 0) return offset >= 0 && offset < limit ? this : default;
        var (atZero, atLimit) = (-offset / slope - 0.5, (limit - offset) / slope - 0.5);
        return slope > 0
            ? new(Within(Math.Ceiling(atZero)), Within(Math.Ceiling(atLimit)))
            : new(Within(Math.Floor(atLimit) + 1), Within(Math.Floor(atZero) + 1));
    }

    private int Within(double value) => (int)Math.Clamp(value, Start, Math.Max(Start, End));
}
