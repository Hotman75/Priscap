using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Mdns;
using PrinterApp.Discovery.Probing;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.App.Printers;

/// <summary>The ways to look for devices around this computer.</summary>
/// <param name="Probe">Asks one address who is there.</param>
/// <param name="Listen">Hears the devices that announce themselves.</param>
/// <param name="Scan">Asks each address around: only when the user wants it.</param>
public sealed record DeviceNetwork(
    Func<DeviceAddress, IDiscoverySource> Probe, Func<IReadOnlyList<IDiscoverySource>> Listen, Func<IReadOnlyList<IDiscoverySource>> Scan)
{
    /// <summary>Null when this computer does not tell.</summary>
    public IMacAddressReader? MacAddresses { get; init; }

    public static DeviceNetwork Local(IMacAddressReader? macAddresses) => new(
        address => new AddressSource(address), () => [new MdnsSource()], () => [new ScanSource(ScanRange.Local())])
    {
        MacAddresses = macAddresses,
    };

    public PrinterFinder Finder(Action<Exception> report) => new(Probe, Listen(), MacAddresses, (_, ex) => report(ex));
}
