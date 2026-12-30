using System.Globalization;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Settings;

/// <summary>The language the user most likely reads: that of the interface, or else that of the system.</summary>
internal static class ReadLanguage
{
    public static string Of(LanguageChoice choice) => choice switch
    {
        LanguageChoice.French => "fr",
        LanguageChoice.English => "en",
        _ => CultureInfo.CurrentUICulture.Name is { Length: > 0 } name ? name : "en",
    };
}
