using System.Net;
using System.Net.Sockets;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

/// <summary>What a user may type to designate a printer: a name, an IP address, with or without a port, or a full address.</summary>
/// <param name="Port">Null when the usual ports are to be tried.</param>
/// <param name="Path">Null when the usual paths are to be tried.</param>
/// <param name="IsSecure">True for ipps://, false for ipp://, null when it was not said.</param>
public sealed record DeviceAddress(string Host, int? Port = null, string? Path = null, bool? IsSecure = null)
{
    public static DeviceAddress? TryParse(string text)
    {
        text = text.Trim();
        var hasScheme = text.Contains("://", StringComparison.Ordinal);
        if (!hasScheme)
        {
            if (!text.StartsWith('[') && IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6) text = $"[{text}]";
            text = "ipp://" + text;
        }
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || !IppUri.IsValid(uri)) return null;
        if (Uri.CheckHostName(uri.Host) is UriHostNameType.Unknown or UriHostNameType.Basic) return null;
        // "010" would be read as 8, and "10" alone as 0.0.0.10: another device would answer.
        if (IPAddress.TryParse(uri.Host, out var v4) && v4.AddressFamily == AddressFamily.InterNetwork && v4.ToString() != uri.Host) return null;
        var path = uri.AbsolutePath.Trim('/');
        // Uri.Host leaves out the zone, without which a link-local address leads nowhere.
        var host = IPAddress.TryParse(uri.IdnHost, out var known) && known.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{known}]" : uri.Host;
        return new(host, uri.Port > 0 ? uri.Port : null, path.Length > 0 ? path : null, hasScheme ? uri.Scheme == "ipps" : null);
    }

    /// <summary>Leaves out the address, which is private.</summary>
    public override string ToString() => nameof(DeviceAddress);
}
