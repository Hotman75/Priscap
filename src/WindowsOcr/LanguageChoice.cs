using Windows.Globalization;

namespace PrinterApp.WindowsOcr;

/// <summary>Works on language tags, such as "fr-FR" or "zh-Hans-CN".</summary>
internal static class LanguageChoice
{
    /// <returns>
    /// The wanted language, whatever its region but in the same writing if possible, or else the first one. Null
    /// when there is none.
    /// </returns>
    public static string? Pick(string wanted, IReadOnlyList<string> installed) =>
        installed.FirstOrDefault(l => l.Equals(wanted, StringComparison.OrdinalIgnoreCase))
        ?? installed.FirstOrDefault(l => IsSame(l, wanted) && Script(l) == Script(wanted))
        ?? installed.FirstOrDefault(l => IsSame(l, wanted))
        ?? (installed.Count > 0 ? installed[0] : null);

    /// <summary>False for a language written without spaces between the words.</summary>
    public static bool HasSpaces(string language) => Primary(language).ToUpperInvariant() is not ("ZH" or "JA");

    private static bool IsSame(string one, string other) => Primary(one).Equals(Primary(other), StringComparison.OrdinalIgnoreCase);

    /// <summary>For instance "Latn". Taiwan and China do not write Chinese with the same signs.</summary>
    private static string Script(string language) => Language.IsWellFormed(language) ? new Language(language).Script : "";

    private static string Primary(string language) => language.Split('-')[0];
}
