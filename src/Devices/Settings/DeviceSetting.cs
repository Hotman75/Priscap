namespace PrinterApp.Devices.Settings;

/// <summary>A setting and its value, in the one property that suits its kind.</summary>
public sealed record DeviceSetting(SettingKind Kind, SettingSource Source)
{
    public SettingClass Class => Kind switch
    {
        SettingKind.DefaultPaper or SettingKind.Sleep or SettingKind.AutoOff or SettingKind.KeySound or SettingKind.ScreenLanguage => SettingClass.Comfort,
        SettingKind.AdminPassword => SettingClass.PageOnly,
        _ => SettingClass.Control,
    };

    /// <summary>A delay; zero means never.</summary>
    public int? Minutes { get; init; }

    /// <summary>The delays the app can set, in minutes; empty when it cannot change this one.</summary>
    public IReadOnlyList<int> Choices { get; init; } = [];

    public bool? IsOn { get; init; }

    public SoundLevel? Sound { get; init; }

    /// <summary>The levels the app can set; empty when it cannot change them.</summary>
    public IReadOnlyList<SoundLevel> SoundChoices { get; init; } = [];

    /// <summary>The languages the app can set; empty when it cannot change it.</summary>
    public IReadOnlyList<LanguageCode> LanguageChoices { get; init; } = [];

    /// <summary>A version, the code of a language or the standard name of a paper.</summary>
    public string? Text { get; init; }
}
