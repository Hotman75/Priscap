using System.Net;
using System.Net.Sockets;

namespace PrinterApp.Ipp.Client;

/// <summary>Carries the bytes of one message over HTTP and brings back those of the answer.</summary>
internal sealed class IppTransport : IDisposable
{
    private readonly Uri _address;
    private readonly IppClientOptions _options;
    private readonly HttpClient _client;

    public IppTransport(Uri printer, IppClientOptions options)
    {
        _address = IppUri.ToHttp(printer);
        _options = options;
        var http = new DeviceHttp(options.ConnectTimeout, options.AcceptCertificate);
        _client = new HttpClient(http.CreateHandler(_address.IdnHost)) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<ReadOnlyMemory<byte>> ExchangeAsync(ReadOnlyMemory<byte> head, Stream? document, TimeSpan? stall, CancellationToken cancellationToken)
    {
        var limit = document is null ? _options.AnswerTimeout : stall ?? _options.DocumentStallTimeout;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(limit);
        using var content = new IppRequestContent(head, document, progress: () => deadline.CancelAfter(limit));
        using var request = new HttpRequestMessage(HttpMethod.Post, _address) { Content = content };
        request.Headers.Accept.Add(new("application/ipp"));
        request.Headers.ExpectContinue = document is not null && _options.ExpectContinue;
        try
        {
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            CheckStatus(response.StatusCode);
            return await BoundedContent.ReadAsync(response.Content, _options.MaximumResponseLength, deadline.Token)
                ?? throw new IppTransportException(IppTransportError.ResponseTooLarge);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            content.DocumentFailure?.Throw();
            throw Translate(ex);
        }
    }

    public void Dispose() => _client.Dispose();

    private static void CheckStatus(HttpStatusCode status)
    {
        if (status == HttpStatusCode.OK) return;
        var error = (int)status is >= 300 and < 400 ? IppTransportError.Redirected : IppTransportError.HttpStatus;
        throw new IppTransportException(error) { HttpStatus = status };
    }

    private static IppTransportException Translate(Exception exception)
    {
        if (exception is OperationCanceledException) return new(IppTransportError.Timeout, exception);
        var refused = DeviceHttp.RefusedCertificate(exception);
        var error = (exception as HttpRequestException)?.HttpRequestError switch
        {
            HttpRequestError.NameResolutionError => IppTransportError.NameNotFound,
            _ when refused is not null => IppTransportError.CertificateRefused,
            HttpRequestError.SecureConnectionError => IppTransportError.SecureConnectionFailed,
            HttpRequestError.ConnectionError when IsRefusal(exception) => IppTransportError.ConnectionRefused,
            HttpRequestError.ConnectionError => IppTransportError.Unreachable,
            HttpRequestError.InvalidResponse => IppTransportError.InvalidResponse,
            _ => IppTransportError.ConnectionLost,
        };
        return new(error, exception) { Certificate = refused };
    }

    private static bool IsRefusal(Exception exception) =>
        exception.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused };
}
