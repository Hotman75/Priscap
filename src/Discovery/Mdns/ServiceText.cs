using System.Text;

namespace PrinterApp.Discovery.Mdns;

/// <summary>The "key=value" texts of a service (RFC 6763, section 6).</summary>
internal static class ServiceText
{
    public static IReadOnlyDictionary<string, string> Read(DnsText text)
    {
        var pairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in text.Strings)
        {
            var parts = Encoding.UTF8.GetString(item.Span).Split('=', 2);
            if (parts[0].Length > 0) pairs.TryAdd(parts[0], parts.Length == 2 ? parts[1] : ""); // the first one wins
        }
        return pairs;
    }

    public static string? Model(IReadOnlyDictionary<string, string> text)
    {
        if (Value(text, "ty") is { } type) return type;
        if (Value(text, "usb_MDL") is { } model) return Value(text, "usb_MFG") is { } maker ? $"{maker} {model}" : model;
        return Value(text, "product")?.Trim('(', ')');
    }

    public static string? Path(IReadOnlyDictionary<string, string> text) => Value(text, "rp")?.Trim('/');

    public static string? Value(IReadOnlyDictionary<string, string> text, string key) =>
        text.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
}
