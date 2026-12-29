using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Status;

/// <summary>Asks a printer of any brand what it complains about, in the words of the standard. Only reads.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class PrinterReasonsReader(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private const string Reasons = "printer-state-reasons";

    private const int MostReasons = 64;

    /// <summary>Fails only when cancelled. The words come without their severity. Empty when the printer says nothing.</summary>
    public async Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken)
    {
        if (ServiceAddresses.Ipp(host, services) is not { } address) return [];
        try
        {
            using var client = new IppClient(address, ServiceAddresses.IppOptions(options ?? new()));
            var response = await client.GetPrinterAttributesAsync([Reasons], cancellationToken: cancellationToken);
            return response.IsSuccess
                ? [.. IppStatusReader.ReadReasons(response.Printer).Take(MostReasons).Select(r => ReasonParts.Of(DeviceWords.Keyword(r)).Word).Distinct()] : [];
        }
        catch (Exception ex) when (ex is IppTransportException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return [];
        }
    }
}
