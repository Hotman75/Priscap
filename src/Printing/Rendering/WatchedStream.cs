namespace PrinterApp.Printing.Rendering;

/// <summary>Tells how far a document has been read, thus how far the printer took it.</summary>
/// <param name="took">Told how many bytes the printer took so far, each time it asks for more and at the end.</param>
internal sealed class WatchedStream(Stream inner, Action<long> took) : Stream
{
    private long _count;
    private long _lastRead = Environment.TickCount64;
    private volatile bool _hasStarted, _isWhole;

    /// <summary>Some of the document has left.</summary>
    public bool HasStarted => _hasStarted;

    /// <summary>All of the document has left.</summary>
    public bool IsWhole => _isWhole;

    /// <summary>Since the document last moved forward.</summary>
    public TimeSpan Idle => TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastRead));

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        // Asking for more means that the printer took what came before.
        Interlocked.Exchange(ref _lastRead, Environment.TickCount64);
        took(_count);
        return Note(await inner.ReadAsync(buffer, cancellationToken));
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count)
    {
        took(_count);
        return Note(inner.Read(buffer, offset, count));
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int Note(int read)
    {
        Interlocked.Exchange(ref _lastRead, Environment.TickCount64);
        _count += read;
        if (read > 0)
        {
            _hasStarted = true;
            return read;
        }
        took(_count);
        _isWhole = true;
        return read;
    }
}
