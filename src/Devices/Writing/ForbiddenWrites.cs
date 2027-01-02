using System.Text;

namespace PrinterApp.Devices.Writing;

/// <summary>
/// What the app never changes in a printer, whatever is asked: its network, its password, its subscription, its
/// region, its software, and putting it back as new. The person does that on the page of the printer itself.
/// </summary>
internal static class ForbiddenWrites
{
    private static readonly string[] Words =
    [
        "password", "passphrase", "ssid", "wireless", "wifi", "adapter", "network", "ipv4", "ipv6", "dhcp",
        "subscription", "region", "country", "firmware", "fwupdate", "reset", "factory", "protection", "serialnumber",
    ];

    /// <summary>True when the address or the form names one of them.</summary>
    public static bool Concerns(string path, ReadOnlyMemory<byte> body)
    {
        var text = $"{path}\n{Encoding.UTF8.GetString(body.Span)}";
        return Words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
    }
}
