using System.Net;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;

namespace PrinterApp.Ipp.Client;

/// <summary>
/// The attributes, then the document as it is read. The length is announced when it is known;
/// otherwise HTTP sends the content in chunks. The document stays open: it belongs to the caller.
/// </summary>
internal sealed class IppRequestContent : HttpContent
{
    private const int BufferLength = 64 * 1024;

    private readonly ReadOnlyMemory<byte> _head;
    private readonly Stream? _document;
    private readonly Action _progress;
    private readonly long? _length;

    public IppRequestContent(ReadOnlyMemory<byte> head, Stream? document, Action progress)
    {
        (_head, _document, _progress) = (head, document, progress);
        _length = document is null ? head.Length
            : document.CanSeek ? head.Length + document.Length - document.Position
            : null;
        Headers.ContentType = new MediaTypeHeaderValue("application/ipp");
    }

    /// <summary>The document itself could not be read: the printer has nothing to do with it.</summary>
    public ExceptionDispatchInfo? DocumentFailure { get; private set; }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(_head, cancellationToken);
        if (_document is null) return;
        var buffer = new byte[BufferLength];
        while (await ReadDocumentAsync(buffer, cancellationToken) is var read and > 0)
        {
            await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            _progress();
        }
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _length ?? 0;
        return _length is not null;
    }

    private async Task<int> ReadDocumentAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await _document!.ReadAsync(buffer, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            DocumentFailure = ExceptionDispatchInfo.Capture(ex);
            throw;
        }
    }
}
