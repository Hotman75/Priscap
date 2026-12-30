using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Mdns;
using PrinterApp.Discovery.Probing;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.App.Printers;

/// <summary>The ways to look for devices around this computer.</summary>
/// <param name="Probe">Asks one address who is there.</param>
/// <param name="Listen">Hears the devices that announce themselves, and asks those this computer already knows.</param>
/// <param name="Scan">Asks each address around: only when the user wants it.</param>
public sealed record DeviceNetwork(
    Func<DeviceAddress, IDiscoverySource> Probe, Func<IReadOnlyList<IDiscoverySource>> Listen, Func<IReadOnlyList<IDiscoverySource>> Scan)
{
    /// <summary>Null when this computer does not tell.</summary>
    public IMacAddressReader? MacAddresses { get; init; }

    /// <summary>Whether this computer is on a network at all.</summary>
    public Func<bool> IsConnected { get; init; } = NetworkPresence.IsConnected;

    /// <param name="macAddresses">Null when this computer does not tell.</param>
    /// <param name="knownHosts">The addresses of the printers that were added to this computer.</param>
    public static DeviceNetwork Local(IMacAddressReader? macAddresses, Func<IReadOnlyList<string>> knownHosts) => new(
        address => new AddressSource(address), () => [new MdnsSource(), new KnownHostsSource(knownHosts, address => new AddressSource(address))], () => [new ScanSource(ScanRange.Local())])
    {
        MacAddresses = macAddresses,
    };

    public PrinterFinder Finder(Action<Exception> report) => new(Probe, Listen(), MacAddresses, (_, ex) => report(ex));
}
