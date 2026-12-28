namespace PrinterApp.PrinterSim.Documents;

/// <summary>
/// Decompresses the lines of a page, for the raster decoders. Like them, it must not share any code with an encoder.
/// </summary>
internal static class PageUnpacker
{
    private const int MaximumPage = 1 << 30, LineEndCode = 128;

    /// <param name="unit">The bytes that are repeated or copied together.</param>
    /// <param name="lineEnd">What byte 128 fills the rest of a line with, or null if the format reserves it.</param>
    public static byte[] Unpack(ReadOnlySpan<byte> data, ref int position, long stride, long height, int unit, byte? lineEnd)
    {
        if (stride > MaximumPage || height > MaximumPage / stride) throw new InvalidDocumentException("The page is too large.");

        var pixels = new byte[stride * height];
        for (var y = 0; y < height;)
        {
            var copies = Take(data, ref position, 1)[0] + 1;
            if (copies > height - y) throw new InvalidDocumentException("There are too many lines.");
            var line = pixels.AsSpan((int)(y * stride), (int)stride);
            Line(data, ref position, line, unit, lineEnd);
            for (var copy = 1; copy < copies; copy++) line.CopyTo(pixels.AsSpan((int)((y + copy) * stride)));
            y += copies;
        }
        return pixels;
    }

    private static void Line(ReadOnlySpan<byte> data, ref int position, Span<byte> line, int unit, byte? lineEnd)
    {
        while (line.Length > 0)
        {
            var control = Take(data, ref position, 1)[0];
            if (control == LineEndCode)
            {
                line.Fill(lineEnd ?? throw new InvalidDocumentException("Control byte 128 is reserved."));
                return;
            }
            var isRun = control < LineEndCode;
            var length = (isRun ? control + 1 : 257 - control) * unit;
            if (length > line.Length) throw new InvalidDocumentException("A line is longer than announced.");
            var source = Take(data, ref position, isRun ? unit : length);
            for (var filled = 0; filled < length; filled += source.Length) source.CopyTo(line[filled..]);
            line = line[length..];
        }
    }

    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> data, ref int position, int length)
    {
        if (length > data.Length - position) throw new InvalidDocumentException("The data is truncated.");
        var taken = data.Slice(position, length);
        position += length;
        return taken;
    }
}
