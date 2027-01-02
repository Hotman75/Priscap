namespace PrinterApp.Bridge.Contract;

/// <summary>The settings that a printer keeps in itself, as it tells them.</summary>
/// <param name="IsComplete">False when it stopped answering on the way.</param>
/// <param name="Items">Only what was told and understood: empty for a printer that says nothing of them.</param>
public sealed record PrinterSettingList(bool IsComplete, IReadOnlyList<PrinterSetting> Items);

/// <summary>A setting and its value, in the one property that suits its kind.</summary>
/// <param name="Minutes">Zero means never.</param>
/// <param name="Choices">The delays the app can set, in minutes; empty when it cannot change this one.</param>
/// <param name="SoundChoices">The levels the app can set; empty when it cannot change them.</param>
/// <param name="LanguageChoices">The codes of the languages the app can set; empty when it cannot change it.</param>
/// <param name="Text">A version, or the code of a language.</param>
public sealed record PrinterSetting(
    PrinterSettingKind Kind, PrinterSettingClass Class, PrinterSettingSource Source,
    int? Minutes, IReadOnlyList<int> Choices, bool? IsOn, KeySoundLevel? Sound, IReadOnlyList<KeySoundLevel> SoundChoices,
    IReadOnlyList<string> LanguageChoices, string? Text, PaperSize? Paper);

public enum PrinterSettingKind
{
    DefaultPaper,
    Sleep,
    AutoOff,
    KeySound,
    ScreenLanguage,
    UpdateCheck,
    AutomaticUpdates,
    OnlineServices,
    SoftwareVersion,
    AdminPassword,
}

/// <summary>How much care it asks for. The app never changes those of <see cref="PageOnly"/>.</summary>
public enum PrinterSettingClass
{
    Comfort,
    Control,
    PageOnly,
}

/// <summary>Where it was read: in the standard of all printers, or in a page of its maker.</summary>
public enum PrinterSettingSource
{
    Standard,
    Maker,
}

public enum KeySoundLevel
{
    Off,
    Soft,
    Medium,
    Loud,
}
