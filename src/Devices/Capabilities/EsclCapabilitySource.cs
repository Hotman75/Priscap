using System.Net;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Capabilities;

/// <param name="scanner">The address of the service, for example http://192.0.2.10/eSCL.</param>
public sealed class EsclCapabilitySource(Uri scanner, ProbeOptions? options = null, TimeProvider? clock = null) : ICapabilitySource
{
    private const int MaximumLength = 1024 * 1024;

    private readonly ProbeOptions _options = options ?? new();

    public CapabilitySource Kind => CapabilitySource.Escl;

    public async Task<IReadOnlyList<Capability>?> ReadAsync(CancellationToken cancellationToken)
    {
        using var client = new HttpClient(new DeviceHttp(_options.ConnectTimeout, _options.AcceptCertificate).CreateHandler(scanner.Host)) { Timeout = Timeout.InfiniteTimeSpan };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.AnswerTimeout);
        try
        {
            using var response = await client.GetAsync($"{scanner.AbsoluteUri.TrimEnd('/')}/ScannerCapabilities", HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            return response.StatusCode == HttpStatusCode.OK && await BoundedContent.ReadAsync(response.Content, MaximumLength, deadline.Token) is { } bytes
                ? EsclCapabilities.Read(bytes, (clock ?? TimeProvider.System).GetUtcNow())
                : null;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }
}
