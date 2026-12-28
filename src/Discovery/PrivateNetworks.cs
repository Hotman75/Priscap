using System.Net;

namespace PrinterApp.Discovery;

/// <summary>The addresses that never designate a machine on the Internet.</summary>
internal static class PrivateNetworks
{
    public static IReadOnlyList<IPNetwork> All { get; } =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("fc00::/7"),
    ];

    public static bool Contain(IPAddress address) => All.Any(n => n.Contains(address));
}
