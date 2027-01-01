namespace PrinterApp.Devices.Settings;

/// <summary>What is known of the settings that a printer keeps in itself.</summary>
public enum SettingKind
{
    /// <summary>The paper of a document that asks for none.</summary>
    DefaultPaper,
    Sleep,
    AutoOff,
    KeySound,
    ScreenLanguage,
    /// <summary>The printer looks for its own updates.</summary>
    UpdateCheck,
    /// <summary>It installs them by itself.</summary>
    AutomaticUpdates,
    /// <summary>It is linked to the services of its maker on the internet.</summary>
    OnlineServices,
    SoftwareVersion,
    /// <summary>Whether its own page asks for one. The password itself is never read.</summary>
    AdminPassword,
}
