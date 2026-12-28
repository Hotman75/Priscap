using System.Net;
using System.Net.Sockets;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;
using PrinterApp.Snmp;

namespace PrinterApp.Devices.Usage;

/// <summary>
/// Asks a printer how much it has printed, and where its ink went. Only HP printers are known to tell
/// the second; most tell the first in the standard table. Only reads.
/// </summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class PrinterUsageReader(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null, SnmpOptions? snmp = null)
{
    private const string HpPage = "/DevMgmt/ProductUsageDyn.xml", PagesColumn = "1.3.6.1.2.1.43.10.2.1.4", UpTime = "printer-up-time";
    private const int MaximumLength = 1024 * 1024, WebPort = 80;

    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Never fails: what is not told is not known.</summary>
    public async Task<PrinterUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var usage = IsHp(model) ? await ReadHpAsync(cancellationToken) : PrinterUsage.Unknown;
        return usage is { Pages: null, HasAnswered: true } ? usage with { Pages = await ReadCounterAsync(cancellationToken) } : usage;
    }

    internal static bool IsHp(string? model) =>
        model is not null && (model.StartsWith("HP ", StringComparison.OrdinalIgnoreCase) || model.StartsWith("Hewlett", StringComparison.OrdinalIgnoreCase));

    /// <summary>Nothing listens on that port, which is sure.</summary>
    private static bool IsRefused(Exception? ex) =>
        ex is SocketException { SocketErrorCode: SocketError.ConnectionRefused } || (ex is not null && IsRefused(ex.InnerException));

    private async Task<PrinterUsage> ReadHpAsync(CancellationToken cancellationToken)
    {
        // A port that did not say whether it has the page may have it.
        bool hasAnswered = false, isUnsure = false;
        using var client = new HttpClient(new DeviceHttp(_options.ConnectTimeout, _options.AcceptCertificate).CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
        // The same small server gives the scanner and these pages.
        foreach (var port in services.Where(s => s.Type == ServiceType.Escl).Select(s => s.Port).Append(WebPort).Distinct())
        {
            // One for each port: a silent one must not take the time of the next.
            using var deadline = Deadline(cancellationToken);
            try
            {
                using var response = await client.GetAsync(new Uri($"http://{host}:{port}{HpPage}"), HttpCompletionOption.ResponseHeadersRead, deadline.Token);
                if (response.StatusCode == HttpStatusCode.OK && await BoundedContent.ReadAsync(response.Content, MaximumLength, deadline.Token) is { } page)
                    return HpUsagePage.Read(page);
                // Busy, it says nothing of what it knows.
                if (response.StatusCode < HttpStatusCode.InternalServerError) hasAnswered = true;
                else isUnsure = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or IppTransportException or OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                isUnsure |= !IsRefused(ex);
            }
        }
        return PrinterUsage.Unknown with { HasAnswered = hasAnswered && !isUnsure };
    }

    /// <summary>For how long the printer has been on, or null when it does not say.</summary>
    public async Task<TimeSpan?> ReadUpTimeAsync(CancellationToken cancellationToken)
    {
        if (ServiceAddresses.Ipp(host, services) is not { } address) return null;
        using var deadline = Deadline(cancellationToken);
        try
        {
            using var client = new IppClient(address, ServiceAddresses.IppOptions(_options));
            var response = await client.GetPrinterAttributesAsync([UpTime], cancellationToken: deadline.Token);
            return response.IsSuccess && response.Printer.TryGetFirst(UpTime, out var value) && value.AsInteger() is > 0 and var seconds ? TimeSpan.FromSeconds(seconds) : null;
        }
        catch (Exception ex) when (ex is IppTransportException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    private async Task<PageCount?> ReadCounterAsync(CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(host.Trim('[', ']'), out var address)) return null;
        using var deadline = Deadline(cancellationToken);
        try
        {
            using var reader = new SnmpReader(address, snmp);
            var counters = (await reader.ReadColumnAsync(PagesColumn, deadline.Token)).Select(c => c.Value.Number).OfType<int>().Where(n => n > 0).ToList();
            return counters.Count > 0 ? new(counters.Sum(n => (long)n), PageCounter.Standard) : null;
        }
        catch (Exception ex) when (ex is SnmpException or SocketException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    private CancellationTokenSource Deadline(CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.AnswerTimeout);
        return deadline;
    }
}
