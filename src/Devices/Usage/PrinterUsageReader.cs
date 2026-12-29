using System.Net;
using System.Net.Sockets;
using PrinterApp.Devices.Hp;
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
    private const string HpPage = "/DevMgmt/ProductUsageDyn.xml", PagesColumn = "1.3.6.1.2.1.43.10.2.1.4", UnitColumn = "1.3.6.1.2.1.43.10.2.1.3", UpTime = "printer-up-time";

    /// <summary>In the standard, the unit of a counter of printed sides.</summary>
    private const int Impressions = 7;

    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Never fails: what is not told is not known.</summary>
    public async Task<PrinterUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var usage = HpPageReader.IsHp(model) ? await ReadHpAsync(cancellationToken) : PrinterUsage.Unknown;
        return usage is { Pages: null, HasAnswered: true } ? usage with { Pages = await ReadCounterAsync(cancellationToken) } : usage;
    }

    private async Task<PrinterUsage> ReadHpAsync(CancellationToken cancellationToken)
    {
        var answer = await new HpPageReader(host, services, _options).ReadAsync(HpPage, cancellationToken);
        return answer.Page is { } page ? HpUsagePage.Read(page) : PrinterUsage.Unknown with { HasAnswered = answer.HasAnswered };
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
            var columns = await reader.ReadColumnsAsync([PagesColumn, UnitColumn], deadline.Token);
            var counters = columns[0].Select(c => c.Value.Number).OfType<int>().Where(n => n > 0).ToList();
            var isPages = columns[0].Count == 1 && columns[1].Select(u => u.Value.Number).ToList() is [Impressions];
            return counters.Count > 0 ? new(counters.Sum(n => (long)n), isPages ? PageCounter.Impressions : PageCounter.Standard) : null;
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
