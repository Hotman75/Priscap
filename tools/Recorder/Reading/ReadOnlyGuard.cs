using System.Net;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Reading;

/// <summary>
/// The only way to the network. Two requests go through: GET of an allowed page without a body, and the
/// IPP operation Get-Printer-Attributes. Everything else stops here, whatever the code above asks for.
/// </summary>
internal sealed class ReadOnlyGuard : DelegatingHandler
{
    private readonly PrinterAddress _printer;

    private ReadOnlyGuard(PrinterAddress printer, HttpMessageHandler network) : base(network) => _printer = printer;

    public static HttpClient CreateClient(PrinterAddress printer) => CreateClient(printer, new SocketsHttpHandler
    {
        // A redirection or a proxy would send a request that was not checked.
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(5),
    });

    /// <summary>With another network, for the tests.</summary>
    internal static HttpClient CreateClient(PrinterAddress printer, HttpMessageHandler network) =>
        new(new ReadOnlyGuard(printer, network)) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 16 * 1024 * 1024 };

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new RefusedRequestException("Only asynchronous requests are checked.");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!;
        if (address.Scheme != Uri.UriSchemeHttp || address.UserInfo != "" || address.Host != _printer.Uri(0, "/").Host)
            throw new RefusedRequestException("This is not the address of the printer.");
        if (request.Headers.Any()) throw new RefusedRequestException("A header could change the meaning of the request.");

        if (request.Method == HttpMethod.Get)
        {
            if (request.Content is not null) throw new RefusedRequestException("A page is read without sending anything.");
            if (!RecordedPaths.IsAllowed(address.PathAndQuery)) throw new RefusedRequestException("This page is not one of those that may be read.");
            if (address.Port != _printer.HttpPort && address.Port != _printer.ScannerPort) throw new RefusedRequestException("This port is not used for the pages.");
        }
        else if (request.Method == HttpMethod.Post)
        {
            if (address.Port != _printer.IppPort || address.PathAndQuery != PrinterAddress.IppPath) throw new RefusedRequestException("This is not the IPP address.");
            // What leaves is what was checked, not what the content could give a second time.
            request.Content = await CheckedAsync(request.Content, cancellationToken);
        }
        else throw new RefusedRequestException($"{request.Method} could change something.");

        return await base.SendAsync(request, cancellationToken);
    }

    private static async Task<HttpContent> CheckedAsync(HttpContent? content, CancellationToken cancel)
    {
        if (content?.Headers.ContentType?.MediaType != "application/ipp") throw new RefusedRequestException("Only IPP may be sent.");
        var body = await content.ReadAsByteArrayAsync(cancel);
        IppMessage message;
        try
        {
            message = IppReader.Read(body);
        }
        catch (IppFormatException)
        {
            throw new RefusedRequestException("The IPP message is damaged.");
        }
        if (message.Code != (ushort)IppOperation.GetPrinterAttributes || message.Document.Length > 0)
            throw new RefusedRequestException("The only IPP operation allowed is Get-Printer-Attributes.");
        return new ByteArrayContent(body) { Headers = { ContentType = new("application/ipp") } };
    }
}
