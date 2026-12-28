using System.Net;
using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Tells the fields about which nothing is known: they could hold something private.</summary>
internal static partial class FieldClassifier
{
    private const string Disclaimer = "THIS DATA SUBJECT TO DISCLAIMER";

    [GeneratedRegex(@"^(?:[-+]?[0-9]{1,6}(?:\.[0-9]+)?|NaN|true|false|yes|no|on|off|enabled|disabled)$", RegexOptions.IgnoreCase)]
    private static partial Regex Plain();

    /// <summary>What is replaced wherever it is.</summary>
    [GeneratedRegex("^(?:[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}|[0-9a-f]{2}(?:[:-][0-9a-f]{2}){5})$", RegexOptions.IgnoreCase)]
    private static partial Regex Identifier();

    [GeneratedRegex("pin|pass|pwd|psk|secret|key|token|credential|code", RegexOptions.IgnoreCase)]
    private static partial Regex Secret();

    [GeneratedRegex(@"^\S{1,512}$")]
    private static partial Regex Word();

    /// <returns>The names of the fields, never their values.</returns>
    public static IReadOnlyList<string> Unknown(IEnumerable<Field> fields) =>
        [.. fields.Where(f => !IsKnown(f)).Select(f => f.Origin == FieldOrigin.XmlAttribute ? $"@{f.Name}" : f.Name).Distinct()];

    private static bool IsKnown(Field field) =>
        PrivateFinder.KindOf(field) is not null || PrivateFields.Names.Contains(field.Name) || IsPublic(field)
        || (!Secret().IsMatch(field.Name) && (Plain().IsMatch(field.Value) || Identifier().IsMatch(field.Value) || IPAddress.TryParse(field.Value, out _)));

    private static bool IsPublic(Field field) => field.Origin switch
    {
        FieldOrigin.IppKeyword => true,
        FieldOrigin.Ipp => PublicAttributes.Names.Contains(field.Name),
        FieldOrigin.XmlAttribute => PublicFields.XmlAttributes.Contains(field.Name),
        FieldOrigin.XmlComment => field.Value.StartsWith(Disclaimer, StringComparison.Ordinal),
        _ => PublicFields.Sentences.Contains(field.Name) || (PublicFields.Words.Contains(field.Name) && Word().IsMatch(field.Value)),
    };
}
