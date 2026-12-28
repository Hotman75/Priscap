namespace PrinterApp.Raster;

/// <summary>Compresses lines into one buffer, kept from page to page, and empties it into the stream.</summary>
/// <param name="hasWhiteEnd">The format has a code for "white until the end of the line": 0x80, in Apple Raster only.</param>
internal sealed class LineWriter(Stream output, bool hasWhiteEnd)
{
    private const int MinimumBuffer = 1 << 16;
    private const byte White = 0xFF, WhiteEnd = 0x80;

    private byte[] _buffer = [];
    private int _used;

    public void WriteHeader(ReadOnlySpan<byte> header)
    {
        Reserve(header.Length);
        header.CopyTo(_buffer.AsSpan(_used));
        _used += header.Length;
    }

    /// <param name="repeat">From 1 to 256.</param>
    public void WriteLine(ReadOnlySpan<byte> line, int bytesPerPixel, int repeat)
    {
        Reserve(2 + PackBits.MaximumLength(line.Length / bytesPerPixel, bytesPerPixel));
        _buffer[_used++] = (byte)(repeat - 1);
        var length = hasWhiteEnd ? LengthBeforeWhite(line, bytesPerPixel) : line.Length;
        _used += PackBits.Encode(line[..length], bytesPerPixel, _buffer.AsSpan(_used));
        if (length < line.Length) _buffer[_used++] = WhiteEnd;
    }

    /// <summary>Hands the compressed lines over to the stream.</summary>
    public void Flush()
    {
        output.Write(_buffer, 0, _used);
        _used = 0;
    }

    public void FlushStream() => output.Flush();

    private void Reserve(int length)
    {
        if (length <= _buffer.Length - _used) return;
        Flush();
        if (length > _buffer.Length) _buffer = new byte[Math.Max(length, MinimumBuffer)];
    }

    /// <summary>In bytes, up to the end of the last pixel that is not white.</summary>
    private static int LengthBeforeWhite(ReadOnlySpan<byte> line, int bytesPerPixel)
    {
        var last = line.LastIndexOfAnyExcept(White);
        return last < 0 ? 0 : (last / bytesPerPixel + 1) * bytesPerPixel;
    }
}
