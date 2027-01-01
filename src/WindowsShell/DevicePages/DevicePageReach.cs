using System.Net;

namespace PrinterApp.WindowsShell.DevicePages;

/// <summary>What the page of a printer may reach: the printer, and nothing else.</summary>
internal sealed class DevicePageReach
{
    /// <summary>The switch that takes it was renamed: each version of the browser knows one of the two.</summary>
    private const string NoDirect = "disable_non_proxied_udp";

    private readonly List<string> _addresses;
    private readonly List<string> _names;
    private readonly HashSet<string> _hosts;

    /// <param name="hosts">As in an address. What is not a proper name is left out: some come from the network, and they end in a command line.</param>
    public DevicePageReach(IEnumerable<string> hosts)
    {
        var proper = hosts.Where(h => h.All(IsPlain)).ToLookup(h => Uri.CheckHostName(h));
        _addresses = [.. proper[UriHostNameType.IPv4].Where(IsWrittenInFull), .. proper[UriHostNameType.IPv6]];
        _names = [.. proper[UriHostNameType.Dns].Where(IsNetworkName)];
        _hosts = new([.. _addresses, .. _names], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>For the browser: no proxy, no direct connection, and no other name or address leads anywhere.</summary>
    public string BrowserArguments =>
        $"--no-proxy-server --webrtc-ip-handling-policy={NoDirect} --force-webrtc-ip-handling-policy={NoDirect} --host-resolver-rules=\"{string.Join(", ", Rules)}\"";

    /// <summary>The first rule that fits is the one that counts, except for what is excluded.</summary>
    private IEnumerable<string> Rules
    {
        get
        {
            // A name comes from an announcement, which anybody can make: it leads to the address already known.
            foreach (var name in _names) yield return _addresses is [var address, ..] ? $"MAP {name} {address}" : $"EXCLUDE {name}";
            yield return "MAP * ~NOTFOUND";
            foreach (var address in _addresses)
            {
                yield return $"EXCLUDE {address}";
                // IPv6 addresses are compared with their brackets or without, depending on the version.
                if (address.StartsWith('[')) yield return $"EXCLUDE {address[1..^1]}";
            }
        }
    }

    /// <summary>For the page itself and the links in it.</summary>
    public bool CanShow(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && IsPrinter(uri);

    /// <summary>For a page within the page.</summary>
    public bool CanFrame(string address) => CanShow(address) || SchemeOf(address) is "about" or "blob" or "data";

    /// <summary>For what the page is made of, and what its scripts ask for.</summary>
    public bool CanLoad(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && (uri.Scheme is "about" or "blob" or "data" || uri.Scheme is "http" or "https" or "ws" or "wss" && IsPrinter(uri));

    private bool IsPrinter(Uri uri) => _hosts.Contains(uri.Host);

    private static string? SchemeOf(string address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.Scheme : null;

    /// <summary>Not this computer, nor a number that a browser reads as an address.</summary>
    private static bool IsNetworkName(string name)
    {
        var last = name.Split('.')[^1];
        return last.Length > 0 && !last.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            && !last.All(char.IsAsciiDigit) && !last.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"1.2" is an address too, for a browser: 1.0.0.2.</summary>
    private static bool IsWrittenInFull(string address) => IPAddress.TryParse(address, out var read) && read.ToString() == address;

    private static bool IsPlain(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':' or '[' or ']';
}
