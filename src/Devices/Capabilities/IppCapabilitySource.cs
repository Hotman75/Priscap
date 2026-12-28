using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Devices.Capabilities;

public sealed class IppCapabilitySource(Uri printer, IppClientOptions? options = null, TimeProvider? clock = null) : ICapabilitySource
{
    public CapabilitySource Kind => CapabilitySource.Ipp;

    public async Task<IReadOnlyList<Capability>?> ReadAsync(CancellationToken cancellationToken)
    {
        using var client = new IppClient(printer, options);
        try
        {
            var response = await client.GetPrinterAttributesAsync(IppCapabilities.Attributes, cancellationToken: cancellationToken);
            if (!response.IsSuccess) return null;
            var read = IppCapabilities.Read(response.Printer, (clock ?? TimeProvider.System).GetUtcNow());
            return read.Count > 0 ? read : null;
        }
        catch (Exception ex) when (ex is IppTransportException or IppFormatException)
        {
            return null;
        }
    }
}
