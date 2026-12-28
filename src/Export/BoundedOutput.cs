namespace PrinterApp.Export;

/// <summary>Keeps what is written as long as it fits, and counts all of it.</summary>
internal sealed class BoundedOutput(long maximum) : Stream
{
    private readonly MemoryStream _kept = new();
    private long _count;

    public bool Fits => _count <= maximum;

    public void CopyKeptTo(Stream output) => _kept.WriteTo(output);

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _count += buffer.Length;
        if (Fits) _kept.Write(buffer);
        else _kept.SetLength(0);
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override long Length => _count;
    public override bool CanWrite => true;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override long Position { get => _count; set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
