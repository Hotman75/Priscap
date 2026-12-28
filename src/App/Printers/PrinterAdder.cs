using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.App.Printers;

/// <summary>Keeps a printer that was found, or that the user designates.</summary>
public sealed class PrinterAdder(PrinterRegistry registry, PrinterFinder finder, Func<DeviceAddress, IDiscoverySource> probe)
{
    public async Task<Guid> AddAsync(DiscoveredDevice device, CancellationToken cancellationToken)
    {
        var identity = await finder.IdentifyAsync(device, cancellationToken);
        return registry.Add(device, identity).Id;
    }

    public async Task<Guid> AddAtAsync(string typed, CancellationToken cancellationToken)
    {
        if (DeviceAddress.TryParse(typed) is not { } address) throw new BridgeException(BridgeErrorCodes.AddressInvalid);
        var failure = DiscoveryError.NoAnswer;
        IReadOnlyList<DiscoveredDevice> found = [];
        var session = new DiscoverySession([probe(address)], (_, ex) =>
        {
            if (ex is DiscoveryException known && known.Error > failure) failure = known.Error;
        });
        await foreach (var devices in session.RunAsync(cancellationToken)) found = devices;
        // One address may lead to a scanner next to the printer: the user asked for a printer.
        var device = found.OrderByDescending(d => PrinterAbilities.CanPrint(d.Services)).FirstOrDefault();
        // The scanner alone would hide that its printer was refused.
        if (device is null || (failure == DiscoveryError.CertificateRefused && !PrinterAbilities.CanPrint(device.Services))) throw new BridgeException(CodeOf(failure));
        return await AddAsync(device, cancellationToken);
    }

    private static string CodeOf(DiscoveryError error) => error switch
    {
        DiscoveryError.NameNotFound => BridgeErrorCodes.NameNotFound,
        DiscoveryError.NotAPrinter => BridgeErrorCodes.NotAPrinter,
        DiscoveryError.CertificateRefused => BridgeErrorCodes.CertificateRefused,
        _ => BridgeErrorCodes.NoAnswer,
    };
}
