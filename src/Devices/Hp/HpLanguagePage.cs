using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads the language of the screen of an HP printer, and the ones it has. The country is another setting, and is never touched.</summary>
internal static class HpLanguagePage
{
    private const string Language = "DeviceLanguage", Support = "DeviceLanguageSupport", List = "LanguageSupport", Item = "Language";

    /// <summary>The printer puts it in the same language by itself.</summary>
    private const string Follower = "PreferredLanguage";

    public static readonly HpChangeable<LanguageCode> Setting = new(Choices, LanguageOf, PrinterWrite.ScreenLanguageTo);

    /// <returns>In the order of the printer; empty when it does not let the language be changed.</returns>
    public static IReadOnlyList<LanguageCode> Choices(ReadOnlyMemory<byte> capabilities) =>
        HpConfigPage.CanChange(capabilities, Support) ? [.. HpConfigPage.Listed(capabilities, List, Item).Select(LanguageCode.Read).OfType<LanguageCode>().Distinct()] : [];

    /// <summary>Null when the page does not tell it, or not clearly.</summary>
    public static LanguageCode? LanguageOf(ReadOnlyMemory<byte> page) =>
        LanguageCode.Read(HpSettingsPages.Read(HpConfigPage.Path, page).FirstOrDefault(s => s.Kind == SettingKind.ScreenLanguage)?.Text);

    public static bool IsSameApartFrom(ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) =>
        HpConfigPage.IsSameApartFrom(HasFollowed(after) ? [Language, Follower] : [Language], before, after);

    private static bool HasFollowed(ReadOnlyMemory<byte> page) => HpXml.Load(page) is { } root
        && root.Descendants().Where(e => e.Name.LocalName is Language or Follower).Select(e => e.Value.Trim()).Distinct().Count() == 1;
}
