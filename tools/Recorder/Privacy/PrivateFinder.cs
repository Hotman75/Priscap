using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Finds the private values of a set of answers, by their place and by their shape.</summary>
internal static partial class PrivateFinder
{
    /// <summary>Shorter, a number or a code could be a part of anything.</summary>
    public const int SafeLength = 4;

    /// <param name="texts">Whole documents and headers.</param>
    /// <param name="models">The names of the model: the names built from them are not private.</param>
    public static IReadOnlyList<(PrivateKind Kind, string Value)> Find(IReadOnlyCollection<string> texts, IReadOnlyCollection<Field> fields, IReadOnlyCollection<string> models)
    {
        var found = new List<(PrivateKind Kind, string Value)>();
        // Before the shapes, which would only see a part of some of these values.
        foreach (var field in fields)
            if (KindOf(field) is { } kind && !IsUnknownPosition(field)) found.Add((kind, kind == PrivateKind.NetworkName && IsXml(field) ? FromHexadecimal(field.Value) : field.Value));
        string[] all = [.. texts, .. fields.Select(f => f.Value)];
        found.AddRange(all.SelectMany(HostNames.Find));
        foreach (var (kind, shape) in PrivateShapes.All)
            foreach (var text in all)
                foreach (Match match in shape.Matches(text)) found.Add((kind, match.Groups["v"].Value.Trim()));
        found.AddRange(fields.Where(f => PrivateFields.Names.Contains(f.Name) && IsCustom(f.Value, models)).Select(f => (PrivateKind.Text, f.Value)));
        return [.. found.Where(f => IsMeaningful(f.Kind, f.Value)).Distinct()];
    }

    public static IReadOnlyList<string> Models(IEnumerable<Field> fields) =>
        [.. fields.Where(f => PrivateFields.Models.Contains(f.Name)).Select(f => f.Value)];

    public static PrivateKind? KindOf(Field field) =>
        (IsXml(field) ? PrivateFields.Xml : PrivateFields.Ipp).TryGetValue(field.Name, out var kind) ? kind : null;

    private static bool IsXml(Field field) => field.Origin is FieldOrigin.XmlElement or FieldOrigin.XmlAttribute;

    /// <summary>What a printer writes when nobody has told it where it is.</summary>
    private static bool IsUnknownPosition(Field field) =>
        field.Value == "NaN" && (field.Name.Equals("Latitude", StringComparison.OrdinalIgnoreCase) || field.Name.Equals("Longitude", StringComparison.OrdinalIgnoreCase));

    /// <summary>Zeros only say that there is no value. What a person types is private whatever it is.</summary>
    private static bool IsMeaningful(PrivateKind kind, string value) => kind is PrivateKind.Text or PrivateKind.NetworkName or PrivateKind.Host
        ? value.Length > 0
        : value.Length >= SafeLength && !value.All(c => c is '0' or ',' or ':' or '-');

    [GeneratedRegex(@"\s*\[[0-9A-F]{6}\]|\bHP(?:[0-9A-F]{12}|[0-9A-F]{6})\b|\.local\.?$|^HP\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Automatic();

    /// <summary>Network interfaces and makers.</summary>
    [GeneratedRegex(@"^(?:(?:eth|wifi|wlan|usb|lo)[0-9]*|HP|Brother|Canon|Epson|Lexmark|Samsung|Xerox|Ricoh|Kyocera)$", RegexOptions.IgnoreCase)]
    private static partial Regex Technical();

    private static bool IsCustom(string name, IReadOnlyCollection<string> models)
    {
        var rest = Automatic().Replace(name, "").Trim();
        return rest.Length > 0 && !Technical().IsMatch(rest) && !models.Any(m => m.Contains(rest, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Some printers write the name of the network in hexadecimal.</summary>
    private static string FromHexadecimal(string value) =>
        value.Length % 2 == 0 && value.All(char.IsAsciiHexDigit) ? ByteText.FromBytes(Convert.FromHexString(value)) : value;
}
