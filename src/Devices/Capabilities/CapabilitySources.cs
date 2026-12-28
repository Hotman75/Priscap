using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Capabilities;

/// <summary>Chooses how to ask a device, from the services it offers.</summary>
public static class CapabilitySources
{
    /// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
    /// <returns>One source per protocol. The encrypted service only serves when there is no other.</returns>
    public static IReadOnlyList<ICapabilitySource> For(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
    {
        var probe = options ?? new();
        var sources = new List<ICapabilitySource>();
        if (ServiceAddresses.Ipp(host, services) is { } printer) sources.Add(new IppCapabilitySource(printer, ServiceAddresses.IppOptions(probe)));
        if (ServiceAddresses.Escl(host, services) is { } scanner) sources.Add(new EsclCapabilitySource(scanner, probe));
        return sources;
    }
}
