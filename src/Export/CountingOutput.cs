namespace PrinterApp.Export;

/// <summary>Counts what goes through it to another stream, which it leaves open.</summary>
internal sealed class CountingOutput(Stream output) : Stream
{
    private long _count;

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        output.Write(buffer);
        _count += buffer.Length;
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override long Length => _count;
    public override bool CanWrite => true;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override long Position { get => _count; set => throw new NotSupportedException(); }
    public override void Flush() => output.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
