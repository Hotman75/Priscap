using System.Globalization;
using System.Text.Json;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.WindowsShell;

/// <summary>The few sentences shown when the interface itself cannot be. Same files as the interface.</summary>
internal static class ShellText
{
    public static string Get(string key, LanguageChoice language)
    {
        var french = language == LanguageChoice.French || (language == LanguageChoice.System
            && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr");
        using var stream = Resources.Open(french ? "locales/fr.json" : "locales/en.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)![key];
    }
}
