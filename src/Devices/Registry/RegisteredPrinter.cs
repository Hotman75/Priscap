using System.Net;
using System.Net.Sockets;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;

namespace PrinterApp.Devices.Registry;

/// <summary>A printer the user keeps. Its identity says which one it is; the address is only where it was last.</summary>
public sealed record RegisteredPrinter(Guid Id, string Name, DeviceIdentity Identity, DateTimeOffset AddedAt)
{
    public string? HostName { get; init; }

    public IReadOnlyList<IPAddress> Addresses { get; init; } = [];

    public IReadOnlyList<DiscoveredService> Services { get; init; } = [];

    public DateTimeOffset SeenAt { get; init; }

    public CapabilitySet Capabilities { get; init; } = CapabilitySet.Empty;

    /// <summary>Whether it prints with ink rather than toner. Null until it tells.</summary>
    public bool? HasInk { get; init; }

    /// <summary>Where to look first, the most reliable first. IPv6 addresses are in brackets.</summary>
    public IEnumerable<string> Hosts =>
        Addresses.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).Select(UrlHost).Concat(HostName is null ? [] : [HostName]);

    /// <summary>Notes where the device was just seen. A service it did not mention this time stays known, unless only its encrypted form is left.</summary>
    internal RegisteredPrinter SeenAs(DiscoveredDevice device, DeviceIdentity identity, DateTimeOffset now) => this with
    {
        Identity = Identity.CompletedBy(identity),
        HostName = device.HostName ?? HostName,
        Addresses = device.Addresses.Count > 0 ? device.Addresses : Addresses,
        Services = [.. device.Services.Concat(Services.Where(old => !IsReplaced(old.Type, device.Services))).OrderBy(s => s.Type).Select(WithoutText)],
        SeenAt = now,
    };

    /// <summary>Leaves out the private data, so that it cannot end in a log by accident.</summary>
    public override string ToString() => $"{nameof(RegisteredPrinter)} {Identity.Model}";

    internal static string UrlHost(IPAddress address) => address.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{address}]" : address.ToString();

    private static bool IsReplaced(ServiceType old, IReadOnlyList<DiscoveredService> seen) => seen.Any(s => s.Type == old || (old, s.Type) is
        (ServiceType.Ipp, ServiceType.Ipps) or (ServiceType.Escl, ServiceType.EsclSecure));

    /// <summary>The text of an announcement ages badly, and may hold more private data than needed.</summary>
    private static DiscoveredService WithoutText(DiscoveredService service) => service with { Text = DiscoveredService.NoText };
}
