using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Private values recognised by what they look like, wherever they are.</summary>
internal static partial class PrivateShapes
{
    /// <summary>The value is the group named "v".</summary>
    public static readonly IReadOnlyList<(PrivateKind Kind, Regex Shape)> All =
    [
        (PrivateKind.Uuid, Uuid()), (PrivateKind.Mac, SeparatedMac()), (PrivateKind.Mac, BareMac()), (PrivateKind.Mac, MacInName()),
        (PrivateKind.MacEnd, MacEndInName()), (PrivateKind.MacEnd, MacEndInBrackets()),
        (PrivateKind.Serial, Serial()), (PrivateKind.Serial, DeviceIdSerial()), (PrivateKind.State, DeviceIdState()),
        (PrivateKind.NetworkName, NetworkNameInJson()), (PrivateKind.Identifier, PrintByMail()), (PrivateKind.Text, Mail()),
    ];

    [GeneratedRegex(@"\b(?<v>[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12})\b", RegexOptions.IgnoreCase)]
    private static partial Regex Uuid();

    [GeneratedRegex(@"\b(?<v>[0-9a-f]{2}([:-])(?:[0-9a-f]{2}\1){4}[0-9a-f]{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeparatedMac();

    [GeneratedRegex(@"\b(?<v>[0-9a-f]{12})\b", RegexOptions.IgnoreCase)]
    private static partial Regex BareMac();

    // The first letters are those of the names that makers build from the address.
    [GeneratedRegex(@"\b(?:HP|NPI|BRW|BRN|EPSON|SEC|KM|RNP|XRX|ET)(?<v>[0-9A-F]{12})\b")]
    private static partial Regex MacInName();

    [GeneratedRegex(@"\b(?:HP|NPI|BRW|BRN|EPSON|SEC|KM|RNP|XRX|ET)(?<v>[0-9A-F]{6})\b")]
    private static partial Regex MacEndInName();

    [GeneratedRegex(@"\[(?<v>[0-9a-f]{6})\]", RegexOptions.IgnoreCase)]
    private static partial Regex MacEndInBrackets();

    [GeneratedRegex("""(?:\bSN|SERN|[Ss]erial ?[Nn]umber|serial-number|serial)["'>:=\s\[]+(?<v>[A-Z0-9]{8,20})\b""")]
    private static partial Regex Serial();

    [GeneratedRegex(@";(?:SN|SERN):(?<v>[^;""]+)")]
    private static partial Regex DeviceIdSerial();

    [GeneratedRegex(@";[SZ]:(?<v>[^;""]+)(?=;)")]
    private static partial Regex DeviceIdState();

    [GeneratedRegex("""ssid"\s*:\s*\[?\s*"(?<v>[^"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex NetworkNameInJson();

    [GeneratedRegex(@"(?<v>[\w.+-]+)@hpeprint\.com", RegexOptions.IgnoreCase)]
    private static partial Regex PrintByMail();

    // In "http://name@host", the name and the host are two values.
    [GeneratedRegex(@"(?<!://[^/\s]*)(?<v>[\w.+-]+@(?!hpeprint\.com)[\w-]+(?:\.[\w-]+)+)", RegexOptions.IgnoreCase)]
    private static partial Regex Mail();
}
