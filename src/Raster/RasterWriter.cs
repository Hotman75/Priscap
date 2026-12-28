namespace PrinterApp.Raster;

/// <summary>
/// Writes pages one after the other, by bands of lines, without keeping a page in memory. The stream is not closed.
/// </summary>
public abstract class RasterWriter
{
    /// <summary>In pixels: more than ten metres at 2400 pixels per inch.</summary>
    public const int MaximumWidth = 1 << 20;

    private const int MaximumRepeat = 256;

    private readonly LineWriter _lines;
    private byte[] _lastLine = [];
    private int _height, _bytesPerPixel, _bytesPerLine, _received, _repeat;
    private bool _isPageOpen;

    private protected RasterWriter(Stream output, int totalPages, bool hasWhiteEnd)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(totalPages);
        TotalPages = totalPages;
        _lines = new(output, hasWhiteEnd);
    }

    /// <summary>The pages begun so far.</summary>
    public int PageCount { get; private set; }

    private protected int TotalPages { get; }

    /// <summary>Adds whole lines, as many as wanted.</summary>
    /// <param name="cancellationToken">Looked at before anything is written.</param>
    public void WriteLines(ReadOnlySpan<byte> lines, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isPageOpen) throw new InvalidOperationException("No page is open.");
        if (lines.Length % _bytesPerLine != 0)
            throw new ArgumentException($"{lines.Length} bytes are not whole lines of {_bytesPerLine} bytes.", nameof(lines));
        var count = lines.Length / _bytesPerLine;
        if (count == 0) return;
        if (count > _height - _received)
            throw new InvalidOperationException($"The page has {_height} lines: {count} more do not fit after {_received}.");

        ReadOnlySpan<byte> current = _lastLine.AsSpan(0, _bytesPerLine);
        for (var rest = lines; !rest.IsEmpty; rest = rest[_bytesPerLine..])
        {
            var line = rest[.._bytesPerLine];
            if (_repeat is > 0 and < MaximumRepeat && line.SequenceEqual(current))
            {
                _repeat++;
                continue;
            }
            if (_repeat > 0) _lines.WriteLine(current, _bytesPerPixel, _repeat);
            current = line;
            _repeat = 1;
        }
        current.CopyTo(_lastLine); // the next band may go on with the same line
        _received += count;
    }

    /// <exception cref="InvalidOperationException">Lines are missing.</exception>
    public void EndPage()
    {
        if (!_isPageOpen) throw new InvalidOperationException("No page is open.");
        if (_received != _height) throw new InvalidOperationException($"The page has {_height} lines, but {_received} were written.");
        _lines.WriteLine(_lastLine.AsSpan(0, _bytesPerLine), _bytesPerPixel, _repeat);
        _lines.Flush();
        _isPageOpen = false;
    }

    /// <summary>Checks that the document is whole, and flushes the stream.</summary>
    /// <exception cref="InvalidOperationException">A page is still open, or pages are missing.</exception>
    public void Finish()
    {
        if (_isPageOpen) throw new InvalidOperationException("The last page is still open.");
        if (PageCount == 0) throw new InvalidOperationException("The document has no page.");
        if (TotalPages > 0 && PageCount != TotalPages)
            throw new InvalidOperationException($"{TotalPages} pages were announced, but {PageCount} were written.");
        _lines.FlushStream();
    }

    /// <param name="page">Already checked.</param>
    /// <param name="header">The bytes that come before its lines.</param>
    private protected void OpenPage(RasterPageHeader page, ReadOnlySpan<byte> header)
    {
        if (_isPageOpen) throw new InvalidOperationException("The previous page is still open.");
        if (TotalPages > 0 && PageCount == TotalPages) throw new InvalidOperationException($"Only {TotalPages} pages were announced.");
        (_height, _bytesPerPixel, _bytesPerLine) = (page.Height, page.BytesPerPixel, page.BytesPerLine);
        (_received, _repeat) = (0, 0);
        if (_lastLine.Length < _bytesPerLine) _lastLine = new byte[_bytesPerLine];
        _lines.WriteHeader(header);
        _isPageOpen = true;
        PageCount++;
    }
}
