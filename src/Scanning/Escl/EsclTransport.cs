using System.Net;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Scanning.Escl;

/// <summary>HTTP with one scanner: every request goes to the address the app was given, whatever the scanner answers.</summary>
internal sealed class EsclTransport : IDisposable
{
    private const int LongestStatus = 1024 * 1024;

    private readonly DeviceHttp _http;
    private readonly HttpClient _client;
    private readonly string _host, _service;
    private readonly ScanTiming _timing;
    private HttpClient? _page;

    public EsclTransport(Uri service, ScanTiming timing, Func<DeviceCertificate, bool>? acceptCertificate)
    {
        _service = service.AbsoluteUri.TrimEnd('/');
        _timing = timing;
        _host = service.Host;
        _http = new(timing.Connect, acceptCertificate);
        _client = new(_http.CreateHandler(_host)) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <returns>Null when the answer is not a status, or does not come.</returns>
    /// <param name="isLast">The next request gets a connection of its own: one that the scanner closes meanwhile would lose it.</param>
    /// <exception cref="HttpRequestException">The scanner is out of reach.</exception>
    public async Task<EsclStatus?> ReadStatusAsync(CancellationToken cancellationToken, bool isLast = false)
    {
        using var deadline = After(_timing.Answer, cancellationToken);
        try
        {
            using var response = await SendAsync(_client, HttpMethod.Get, "ScannerStatus", null, deadline.Token, isLast);
            return response.StatusCode == HttpStatusCode.OK && await BoundedContent.ReadAsync(response.Content, LongestStatus, deadline.Token) is { } bytes
                ? EsclStatus.Read(bytes) : null;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException || ex is HttpRequestException http && !IsOutOfReach(http))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<HttpResponseMessage> CreateAsync(byte[] settings, CancellationToken cancellationToken)
    {
        using var deadline = After(_timing.Start, cancellationToken);
        using var content = new ByteArrayContent(settings);
        content.Headers.ContentType = new("text/xml");
        return await SendAsync(_client, HttpMethod.Post, "ScanJobs", content, deadline.Token);
    }

    /// <summary>The scanner receives this request once, or never. The content is still to be read, before the next page is asked for.</summary>
    public Task<HttpResponseMessage> NextPageAsync(string job, CancellationToken cancellationToken)
    {
        _page?.Dispose();
        var handler = _http.CreateHandler(_host);
        handler.ConnectCallback = new SingleConnection(_timing.OutOfReach).ConnectAsync;
        _page = new(handler) { Timeout = Timeout.InfiniteTimeSpan };
        return SendAsync(_page, HttpMethod.Get, $"ScanJobs/{job}/NextDocument", null, cancellationToken);
    }

    /// <summary>Never fails: a scan that is already over cannot be stopped, and a scanner out of reach will give up by itself.</summary>
    public async Task StopAsync(string job)
    {
        using var deadline = After(_timing.Stop, CancellationToken.None);
        try
        {
            using var response = await SendAsync(_client, HttpMethod.Delete, $"ScanJobs/{job}", null, deadline.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException)
        {
        }
    }

    public void Dispose()
    {
        _page?.Dispose();
        _client.Dispose();
    }

    /// <summary>No connection could be made, so that the scanner received nothing.</summary>
    public static bool IsOutOfReach(HttpRequestException failure) =>
        !WasAlreadyAsked(failure)
        && failure.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError or HttpRequestError.SecureConnectionError;

    private static bool WasAlreadyAsked(Exception? failure)
    {
        while (failure is not (null or SingleConnection.AlreadyAskedException)) failure = failure.InnerException;
        return failure is not null;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken, bool isLast = false)
    {
        using var request = new HttpRequestMessage(method, $"{_service}/{path}") { Content = content };
        if (isLast) request.Headers.ConnectionClose = true;
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException ex) when (ex.InnerException is TimeoutException && !cancellationToken.IsCancellationRequested)
        {
            // Only the connection has a limit of its own: a device that is off is told apart from one that does not answer.
            throw new HttpRequestException(HttpRequestError.ConnectionError, "The connection took too long.", ex);
        }
    }

    private static CancellationTokenSource After(TimeSpan limit, CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(limit);
        return deadline;
    }
}
