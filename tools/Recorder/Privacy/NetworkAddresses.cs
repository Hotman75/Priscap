using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>IP addresses: the only values whose replacement may have another length.</summary>
internal static partial class NetworkAddresses
{
    private const string FakeIPv4 = "192.0.2.10", FakeIPv6 = "2001:db8::1"; // reserved for documentation

    // "1.3.6.1.2" is not an address: it has more than four numbers.
    [GeneratedRegex(@"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?!\d|\.\d)")]
    private static partial Regex IPv4();

    [GeneratedRegex(@"(?<![\w:.])[0-9a-f]{0,4}(?::[0-9a-f]{0,4}){2,7}(?![\w:])", RegexOptions.IgnoreCase)]
    private static partial Regex IPv6();

    public static string Replace(string text) =>
        IPv4().Replace(IPv6().Replace(text, m => IsPrivateIPv6(m.Value) ? FakeIPv6 : m.Value), m => IsPrivateIPv4(m.Value) ? FakeIPv4 : m.Value);

    public static int CountPrivate(string text) =>
        IPv4().Matches(text).Count(m => IsPrivateIPv4(m.Value)) + IPv6().Matches(text).Count(m => IsPrivateIPv6(m.Value));

    /// <summary>Everything but this machine, the masks, the address of no one and the numbers of versions.</summary>
    private static bool IsPrivateIPv4(string address) =>
        address is not ("127.0.0.1" or "0.0.0.0" or "1.0.0.0" or "2.0.0.0" or "1.3.6.1")
        && !address.StartsWith("192.0.2.", StringComparison.Ordinal) && !address.StartsWith("255.", StringComparison.Ordinal);

    private static bool IsPrivateIPv6(string address) =>
        IPAddress.TryParse(address, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6
        && !ip.Equals(IPAddress.IPv6Any) && !ip.Equals(IPAddress.IPv6Loopback)
        && !address.StartsWith("2001:db8:", StringComparison.OrdinalIgnoreCase);
}
