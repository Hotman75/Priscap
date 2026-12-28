using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PrinterApp.Discovery.Mdns;

/// <summary>One address of this machine, on one network interface: where questions leave from.</summary>
public sealed record MdnsLink(IPAddress Address, int InterfaceIndex, int PrefixLength)
{
    /// <summary>Everything that is directly reachable through this interface.</summary>
    public IReadOnlyList<IPNetwork> Networks { get; init; } = [Network(Address, PrefixLength)];

    public static IReadOnlyList<MdnsLink> Loopback { get; } =
    [
        new(IPAddress.Loopback, NetworkInterface.LoopbackInterfaceIndex, 8),
        .. Socket.OSSupportsIPv6 ? [new(IPAddress.IPv6Loopback, NetworkInterface.IPv6LoopbackInterfaceIndex, 128)] : (MdnsLink[])[],
    ];

    /// <summary>The networks this machine is on: neither the loopback, nor a tunnel or a dial-up link. IPv4 first.</summary>
    public static IReadOnlyList<MdnsLink> Active()
    {
        var links = new List<MdnsLink>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces().Where(IsLocalNetwork))
        {
            var properties = network.GetIPProperties();
            var networks = properties.UnicastAddresses.Where(u => u.PrefixLength > 0).Select(u => Network(u.Address, u.PrefixLength)).Distinct().ToList();
            foreach (var unicast in properties.UnicastAddresses)
            {
                if (Index(network, properties, unicast.Address) is { } index) links.Add(new(unicast.Address, index, unicast.PrefixLength) { Networks = networks });
            }
        }
        return [.. links.OrderBy(l => l.Address.AddressFamily)];
    }

    /// <summary>An answer from further away does not come from a neighbour, and is ignored.</summary>
    public bool Reaches(IPAddress sender)
    {
        if (IPAddress.IsLoopback(Address)) return IPAddress.IsLoopback(sender);
        return sender.IsIPv6LinkLocal || Networks.Any(n => n.Contains(sender));
    }

    /// <summary>
    /// The address under which a device that announces this one can be reached, or null when it makes no
    /// sense here. Other private networks are kept: some routers relay the announcements between them.
    /// </summary>
    public IPAddress? Locate(IPAddress announced)
    {
        if (!Reaches(announced) && (IPAddress.IsLoopback(Address) || !PrivateNetworks.Contain(announced))) return null;
        // A link-local IPv6 address only has a meaning together with its interface.
        return announced.IsIPv6LinkLocal ? new IPAddress(announced.GetAddressBytes(), InterfaceIndex) : announced;
    }

    private static bool IsLocalNetwork(NetworkInterface network) =>
        network is { OperationalStatus: OperationalStatus.Up, SupportsMulticast: true }
        && network.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp);

    /// <summary>In IPv6 the link-local address is enough: every device on the network answers to it.</summary>
    private static int? Index(NetworkInterface network, IPInterfaceProperties properties, IPAddress address) => address switch
    {
        { AddressFamily: AddressFamily.InterNetwork } when network.Supports(NetworkInterfaceComponent.IPv4) => properties.GetIPv4Properties().Index,
        { IsIPv6LinkLocal: true } when network.Supports(NetworkInterfaceComponent.IPv6) => properties.GetIPv6Properties().Index,
        _ => null,
    };

    private static IPNetwork Network(IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        for (var i = 0; i < bytes.Length; i++) bytes[i] &= (byte)(0xFF00 >> Math.Clamp(prefixLength - i * 8, 0, 8));
        return new(new IPAddress(bytes), prefixLength);
    }
}
