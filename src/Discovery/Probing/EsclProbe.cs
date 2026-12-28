using System.Net;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

/// <summary>Reads who a scanner is over eSCL. Scans nothing.</summary>
internal sealed class EsclProbe(ProbeOptions options)
{
    private const string Path = "eSCL";
    private const int MaximumLength = 1024 * 1024;

    public async Task<ProbeResult> ReadAsync(string host, int port, bool isSecure, CancellationToken cancellationToken)
    {
        var http = new DeviceHttp(options.ConnectTimeout, options.AcceptCertificate);
        using var client = new HttpClient(http.CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.AnswerTimeout);
        try
        {
            var address = new Uri($"{(isSecure ? "https" : "http")}://{host}:{port}/{Path}/ScannerCapabilities");
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode != HttpStatusCode.OK
                || await BoundedContent.ReadAsync(response.Content, MaximumLength, deadline.Token) is not { } bytes
                || ScannerIdentity.Read(bytes) is not { } identity) return new(null, DiscoveryError.NotAPrinter);
            return new(new(isSecure ? ServiceType.EsclSecure : ServiceType.Escl, port, Path, DiscoveredService.NoText))
            {
                Model = identity.Model,
                Uuid = identity.Uuid,
            };
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DeviceHttp.RefusedCertificate(ex) is { } certificate) return new(null, DiscoveryError.CertificateRefused) { Certificate = certificate };
            return new(null, (ex as HttpRequestException)?.HttpRequestError == HttpRequestError.NameResolutionError
                ? DiscoveryError.NameNotFound
                : DiscoveryError.NoAnswer);
        }
    }
}
