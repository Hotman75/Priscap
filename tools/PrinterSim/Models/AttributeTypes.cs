using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Models;

/// <summary>
/// The IPP type of an attribute, found from its name (RFC 8011, PWG 5100). The recordings are in a
/// readable notation that did not keep the types.
/// </summary>
internal static class AttributeTypes
{
    private static readonly HashSet<string> Enums =
        ["printer-state", "job-state", "operations-supported", "landscape-orientation-requested-preferred"];

    private static readonly string[] EnumPrefixes = ["finishings", "orientation-requested", "print-quality"];

    private static readonly Dictionary<string, IppTag> Texts = Index(
        (IppTag.Uri, ["printer-uri-supported", "printer-more-info", "printer-uuid", "printer-icons",
            "printer-supply-info-uri", "job-uri", "job-printer-uri", "printer-uri"]),
        (IppTag.Text, ["printer-info", "printer-location", "printer-make-and-model", "printer-state-message", "status-message",
            "printer-device-id", "printer-organization", "printer-organizational-unit", "printer-alert-description",
            "printer-supply-description", "printer-firmware-string-version", "document-format-version-supported"]),
        (IppTag.Name, ["printer-name", "printer-dns-sd-name", "marker-names", "marker-colors", "printer-firmware-name",
            "resolver-name", "job-name", "job-originating-user-name", "printer-wifi-ssid"]),
        (IppTag.OctetString, ["printer-alert", "printer-supply", "printer-input-tray", "printer-output-tray", "printer-firmware-version"]),
        (IppTag.MimeMediaType, ["document-format", "document-format-default", "document-format-supported"]),
        (IppTag.UriScheme, ["reference-uri-schemes-supported"]));

    public static bool IsEnum(string name) =>
        Enums.Contains(name) || EnumPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));

    public static IppTag OfText(string name)
    {
        if (Texts.TryGetValue(name, out var tag)) return tag;
        if (name.StartsWith("charset-", StringComparison.Ordinal) || name == "attributes-charset") return IppTag.Charset;
        return name.Contains("natural-language", StringComparison.Ordinal) ? IppTag.NaturalLanguage : IppTag.Keyword;
    }

    private static Dictionary<string, IppTag> Index(params (IppTag Tag, string[] Names)[] lists) =>
        lists.SelectMany(l => l.Names, (l, name) => (name, l.Tag)).ToDictionary(p => p.name, p => p.Tag);
}
