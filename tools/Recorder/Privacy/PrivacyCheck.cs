using System.Net;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Looks for private values in what is about to be written.</summary>
internal static class PrivacyCheck
{
    /// <summary>Private values recognised by their place or their shape. Only categories and lengths are given.</summary>
    /// <param name="accepts">Whether a value is known to be fictitious.</param>
    public static IReadOnlyList<string> Find(
        IReadOnlyCollection<string> texts, IReadOnlyCollection<Field> fields, IReadOnlyCollection<string> models, Func<PrivateKind, string, bool> accepts)
    {
        var found = PrivateFinder.Find(texts, fields, models).Where(f => !accepts(f.Kind, f.Value)).Select(f => $"{f.Kind}, {f.Value.Length} characters").ToList();
        var addresses = texts.Concat(fields.Select(f => f.Value)).Sum(NetworkAddresses.CountPrivate);
        if (addresses > 0) found.Add($"IP address, {addresses} times");
        return found;
    }

    /// <summary>The names of the fields where something private is left.</summary>
    public static IReadOnlyList<string> FieldsLeft(Anonymizer anonymizer, IEnumerable<Field> fields, IReadOnlyCollection<string> models) =>
        [.. fields.Where(f => Left(anonymizer, [], [f], models).Count > 0).Select(f => f.Name).Distinct()];

    /// <param name="anonymizer">Knows the values that were replaced: none may be left.</param>
    /// <exception cref="PrivateDataException">There is one.</exception>
    public static void Require(Anonymizer anonymizer, IReadOnlyCollection<string> texts, IReadOnlyCollection<Field> fields, IReadOnlyCollection<string> models)
    {
        var found = Left(anonymizer, texts, fields, models);
        if (found.Count > 0) throw new PrivateDataException($"Private values are left: {string.Join("; ", found.Distinct())}.");
    }

    private static List<string> Left(
        Anonymizer anonymizer, IReadOnlyCollection<string> texts, IReadOnlyCollection<Field> fields, IReadOnlyCollection<string> models) =>
    [
        .. Find(texts, fields, models, anonymizer.Values.Made),
        .. texts.Concat(fields.Select(f => f.Value)).SelectMany(Readings).SelectMany(anonymizer.Remaining).Select(k => $"{k}, already known"),
    ];

    /// <summary>The text as it is, and as a reader of XML or of an address would understand it.</summary>
    private static IEnumerable<string> Readings(string text)
    {
        var readable = ByteText.ToReadable(text);
        return [text, ByteText.FromReadable(WebUtility.HtmlDecode(readable)), ByteText.FromReadable(Uri.UnescapeDataString(readable))];
    }
}
