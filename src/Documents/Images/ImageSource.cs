using SkiaSharp;

namespace PrinterApp.Documents.Images;

/// <summary>
/// Gives Skia the parts of the file it asks for. Its own adapter lets exceptions cross native code when the
/// disk fails, or when a damaged file asks to skip more than 2 GB.
/// </summary>
/// <param name="content">Stays open when this is closed.</param>
internal sealed class ImageSource(Stream content) : SKAbstractManagedStream
{
    private Exception? _failure;

    /// <summary>More was asked for after the last byte.</summary>
    public bool HasRunOut { get; private set; }

    /// <summary>Skia takes a failed read for the end of the file, which would be told as a damaged one.</summary>
    public void ThrowIfFailed()
    {
        if (_failure is not null) throw new DocumentException(DocumentError.Unreadable, _failure);
    }

    /// <param name="buffer">0 to skip the bytes.</param>
    protected override unsafe nint OnRead(nint buffer, nint size) => Try(() =>
    {
        if (size <= 0) return 0;
        var length = (int)Math.Min(size, Math.Min(int.MaxValue, content.Length - content.Position));
        if (length <= 0)
        {
            HasRunOut = true;
            return 0;
        }
        if (buffer != 0) return content.ReadAtLeast(new Span<byte>((void*)buffer, length), length, throwOnEndOfStream: false);
        content.Position += length;
        return length;
    });

    protected override nint OnPeek(nint buffer, nint size) => Try(() =>
    {
        var position = content.Position;
        var length = OnRead(buffer, size);
        content.Position = position;
        return length;
    });

    protected override bool OnIsAtEnd() => Try(() => content.Position >= content.Length ? 1 : 0) != 0 || _failure is not null;

    protected override bool OnHasPosition() => true;

    protected override bool OnHasLength() => true;

    protected override bool OnRewind() => OnSeek(0);

    protected override nint OnGetPosition() => Try(() => (nint)content.Position);

    protected override nint OnGetLength() => Try(() => (nint)content.Length);

    protected override bool OnSeek(nint position) => MoveTo(position);

    protected override bool OnMove(int offset) => Try(() => MoveTo(content.Position + offset) ? 1 : 0) != 0;

    /// <summary>Two readers cannot share one stream.</summary>
    protected override nint OnCreateNew() => 0;

    private bool MoveTo(long position) => Try(() =>
    {
        content.Position = Math.Clamp(position, 0, content.Length);
        return 1;
    }) != 0;

    private nint Try(Func<nint> action)
    {
#pragma warning disable CA1031 // The stream may come from anywhere, and its exception is given back later.
        try
        {
            return action();
        }
        catch (Exception e)
        {
            _failure ??= e;
            return 0;
        }
#pragma warning restore CA1031
    }
}
