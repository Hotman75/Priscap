using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;

namespace PrinterApp.Storage.Journal;

/// <summary>
/// Replaces private values by stable aliases before anything is written: the same address
/// always gets the same alias, so a log stays useful without revealing anything.
/// </summary>
public sealed partial class PrivacyFilter
{
    /// <summary>Values declared by the app: replaced wherever they appear.</summary>
    private readonly ConcurrentDictionary<string, string> _declared = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Values recognized by their shape. Kept apart: "192.0.2.1" must not be replaced inside "192.0.2.15".</summary>
    private readonly ConcurrentDictionary<string, string> _recognized = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _counters = new();

    /// <summary>Declares a value that must never be written: serial number, Wi-Fi name, user folder…</summary>
    public void Hide(string value, string kind)
    {
        if (!string.IsNullOrWhiteSpace(value)) _declared.GetOrAdd(value, _ => NewAlias(kind));
    }

    public string Clean(string text)
    {
        // Longest first: a value can contain another one.
        foreach (var (value, alias) in _declared.OrderByDescending(a => a.Key.Length))
            text = text.Replace(value, alias, StringComparison.OrdinalIgnoreCase);
        // First: a file name can hold anything, even what looks like an address.
        text = QuotedFile().Replace(text, m => $"{m.Groups[1].Value}{AliasOf(m.Groups[2].Value, "file")}{Path.GetExtension(m.Groups[2].Value)}{m.Groups[1].Value}");
        text = MacAddress().Replace(text, m => AliasOf(m.Value, "mac"));
        text = Ipv4Address().Replace(text, m => AliasOf(m.Value, "ip"));
        text = Ipv6Candidate().Replace(text, m => HideIpv6(m.Value));
        text = MailAddress().Replace(text, m => AliasOf(m.Value, "mail"));
        text = LocalHost().Replace(text, m => AliasOf(m.Value, "host"));
        return UserFolder().Replace(text, "$1<user>");
    }

    /// <summary>A time looks like an address, and a word can be stuck to a real one ("read:2001:…").</summary>
    private string HideIpv6(string candidate)
    {
        for (var start = 0; ; start++)
        {
            var address = candidate[start..];
            if (address.Contains(':') && IPAddress.TryParse(address, out _)) return candidate[..start] + AliasOf(address, "ip");
            start = candidate.IndexOf(':', start);
            if (start < 0) return candidate;
        }
    }

    private string AliasOf(string value, string kind) =>
        _recognized.GetOrAdd(value, _ => NewAlias(kind));

    private string NewAlias(string kind) => $"<{kind}-{_counters.AddOrUpdate(kind, 1, (_, n) => n + 1)}>";

    /// <summary>Windows errors quote the file they are about: its name can say what a document is, and hold an apostrophe.</summary>
    [GeneratedRegex(@"(['""])((?:[a-z]:[\\/]|\\\\)(?:(?!\1(?![\p{L}\p{N}]))[^\r\n])+)\1(?![\p{L}\p{N}])", RegexOptions.IgnoreCase)]
    private static partial Regex QuotedFile();

    [GeneratedRegex(@"\b[0-9a-f]{2}(?:[:-][0-9a-f]{2}){5}\b", RegexOptions.IgnoreCase)]
    private static partial Regex MacAddress();

    [GeneratedRegex(@"(?<!\d\.?)(?:\d{1,3}\.){3}\d{1,3}(?!\.?\d)")]
    private static partial Regex Ipv4Address();

    /// <summary>Anything that could hold an IPv6 address; <see cref="HideIpv6"/> then checks it.</summary>
    [GeneratedRegex(@"(?<![0-9a-f:])[0-9a-f:]{2,}(?:[0-9a-f]|::)(?![0-9a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex Ipv6Candidate();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+")]
    private static partial Regex MailAddress();

    /// <summary>The name of a device on the network: often its model and its hardware address.</summary>
    [GeneratedRegex(@"\b[a-z0-9](?:[\w-]*[a-z0-9])?\.local\b", RegexOptions.IgnoreCase)]
    private static partial Regex LocalHost();

    [GeneratedRegex(@"([a-z]:[\\/]+Users[\\/]+)[^\\/\r\n""']+", RegexOptions.IgnoreCase)]
    private static partial Regex UserFolder();
}
