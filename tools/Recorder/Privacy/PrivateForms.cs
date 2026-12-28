using System.Globalization;
using System.Net;
using System.Security;
using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Gives the fictitious value for a rank and an attempt.</summary>
internal delegate string FakeMaker(int rank, int attempt);

/// <summary>All the ways in which one private value may be written.</summary>
internal static partial class PrivateForms
{
    [GeneratedRegex("&#(?<v>[0-9]+);")]
    private static partial Regex DecimalReference();

    public static IEnumerable<(PrivateKind Kind, string Form, FakeMaker Fake)> Of(PrivateKind kind, string value) => kind switch
    {
        PrivateKind.Uuid when Guid.TryParse(value, out var uuid) => OfUuid(uuid),
        PrivateKind.Mac when Digits(value) is { Length: 12 } mac => OfMac(mac),
        PrivateKind.Uuid or PrivateKind.Mac => [Same(PrivateKind.Identifier, value)], // not one, in spite of the name of its field
        PrivateKind.Text => OfText(kind, value),
        PrivateKind.NetworkName => [.. OfText(kind, value), .. OfNetworkName(value)],
        PrivateKind.Host => OfHost(value),
        _ => [Same(kind, value)],
    };

    private static (PrivateKind, string, FakeMaker) Same(PrivateKind kind, string form) =>
        (kind, form, (rank, attempt) => FictitiousValue.Create(kind, form, rank, attempt));

    private static IEnumerable<(PrivateKind, string, FakeMaker)> OfUuid(Guid uuid)
    {
        yield return Same(PrivateKind.Uuid, uuid.ToString("D"));
        yield return (PrivateKind.Uuid, uuid.ToString("N"), (rank, _) => FictitiousValue.Create(PrivateKind.Uuid, "", rank).Replace("-", "", StringComparison.Ordinal));
    }

    private static IEnumerable<(PrivateKind, string, FakeMaker)> OfMac(string mac)
    {
        foreach (var separator in new[] { "", ":", "-" })
            yield return (PrivateKind.Mac, Separate(mac, separator), (rank, _) => Separate(FictitiousValue.Create(PrivateKind.Mac, mac, rank), separator));
        yield return (PrivateKind.Mac, FromHexadecimal(mac), (rank, _) => FromHexadecimal(FictitiousValue.Create(PrivateKind.Mac, mac, rank)));
        if (mac[^6..] != "000000") yield return (PrivateKind.MacEnd, mac[^6..], (rank, _) => FictitiousValue.Create(PrivateKind.Mac, mac, rank)[^6..]);
    }

    private static IEnumerable<(PrivateKind, string, FakeMaker)> OfText(PrivateKind kind, string value)
    {
        yield return Same(kind, value);
        var decoded = WebUtility.HtmlDecode(ByteText.ToReadable(value));
        var numbered = WebUtility.HtmlEncode(decoded); // "&#233;"
        string[] forms =
        [
            decoded, SecurityElement.Escape(decoded), SecurityElement.Escape(decoded).Replace("&apos;", "'", StringComparison.Ordinal).Replace("&quot;", "\"", StringComparison.Ordinal),
            numbered, DecimalReference().Replace(numbered, m => $"&#x{int.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture):X};"), Uri.EscapeDataString(decoded),
        ];
        foreach (var form in forms) yield return Same(kind, ByteText.FromReadable(form));
        if (decoded.All(c => c <= 0xFF)) yield return Same(kind, decoded); // a page in Latin-1
    }

    private static IEnumerable<(PrivateKind, string, FakeMaker)> OfNetworkName(string value) =>
        new[] { value, ByteText.FromReadable(WebUtility.HtmlDecode(ByteText.ToReadable(value))) }.Select(form =>
            (PrivateKind.NetworkName, ToHexadecimal(form),
                (FakeMaker)((rank, attempt) => ToHexadecimal(FictitiousValue.Create(PrivateKind.NetworkName, form, rank, attempt)).ToLowerInvariant())));

    private static IEnumerable<(PrivateKind, string, FakeMaker)> OfHost(string host)
    {
        yield return Same(PrivateKind.Host, host);
        if (HostNames.Label(host) is { } label && label != host) yield return Same(PrivateKind.Host, label);
    }

    private static string ToHexadecimal(string value) => Convert.ToHexString(ByteText.ToBytes(value));

    private static string FromHexadecimal(string digits) => ByteText.FromBytes(Convert.FromHexString(digits));

    private static string? Digits(string value)
    {
        var digits = value.Replace(":", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        return digits.All(char.IsAsciiHexDigit) ? digits : null;
    }

    private static string Separate(string digits, string separator) => string.Join(separator, digits.Chunk(2).Select(pair => new string(pair)));
}
