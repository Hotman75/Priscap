using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Names of machines, in the addresses and in the names of the local network.</summary>
internal static partial class HostNames
{
    /// <summary>Authors of standards and makers of printers, whose names are in schemas and in links.</summary>
    private static readonly string[] Public =
    [
        "w3.org", "pwg.org", "iana.org", "ietf.org", "xmlsoap.org", "oasis-open.org", "openprinting.org", "mopria.org", "schemas.android.com",
        "hp.com", "hpeprint.com", "hpconnected.com", "hpsmart.com", "epson.com", "epson.net", "epsonconnect.com", "brother.com", "canon.com",
        "lexmark.com", "xerox.com", "kyoceradocumentsolutions.com", "ricoh.com", "samsung.com", "konicaminolta.com", "oki.com",
        "microsoft.com", "apple.com", "google.com", "adobe.com",
    ];

    /// <summary>Too common to be looked for alone.</summary>
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase) { "printer", "scanner", "print", "localhost" };

    [GeneratedRegex("""\b[a-z][a-z0-9+.-]*://(?:[^/\s@<>"']*@)?(?<v>[^/:\s<>"'?#\[\]@;,()]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex InAddress();

    [GeneratedRegex("""\b[a-z][a-z0-9+.-]*://(?<v>[^/\s@<>"']+)@""", RegexOptions.IgnoreCase)]
    private static partial Regex Account();

    [GeneratedRegex("""(?<v>[^\s/<>"'=,;:@()\[\]]+\.local)(?![\w-])""", RegexOptions.IgnoreCase)]
    private static partial Regex Local();

    [GeneratedRegex(@"^[0-9.]+$")]
    private static partial Regex Address();

    /// <summary>Its private part is the MAC address, which is replaced everywhere.</summary>
    [GeneratedRegex(@"^HP(?:[0-9A-F]{12}|[0-9A-F]{6})(?:\.local)?$")]
    private static partial Regex Automatic();

    public static IEnumerable<(PrivateKind Kind, string Value)> Find(string text)
    {
        foreach (Match account in Account().Matches(text)) yield return (PrivateKind.Text, account.Groups["v"].Value);
        foreach (var match in InAddress().Matches(text).Concat(Local().Matches(text)))
        {
            var host = match.Groups["v"].Value.TrimEnd('.');
            if (host.Length > 0 && !Address().IsMatch(host) && !Automatic().IsMatch(host) && !IsPublic(host)) yield return (PrivateKind.Host, host);
        }
    }

    /// <summary>The name without its domain, or null if it is too common.</summary>
    public static string? Label(string host) => host.Split('.')[0] is var label && Common.Contains(label) ? null : label;

    private static bool IsPublic(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || Public.Any(p => host.Equals(p, StringComparison.OrdinalIgnoreCase) || host.EndsWith($".{p}", StringComparison.OrdinalIgnoreCase));
}
