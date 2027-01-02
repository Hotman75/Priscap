namespace PrinterApp.Bridge.Contract;

/// <param name="Minutes">One of the choices that the printer gave.</param>
public sealed record SleepChoice(string Id, int Minutes);

/// <param name="Level">One of the choices that the printer gave.</param>
public sealed record KeySoundChoice(string Id, KeySoundLevel Level);

/// <param name="Language">The code of one of the choices that the printer gave.</param>
public sealed record ScreenLanguageChoice(string Id, string Language);

/// <param name="Before">What it was at just before, to come back to it; null when it is not known.</param>
/// <param name="Now">What the printer said it is at afterwards; null when it is not known.</param>
public sealed record SettingChange(SettingChangeResult Result, int? Before, int? Now);

/// <param name="Before">What it was at just before, to come back to it; null when it is not known.</param>
/// <param name="Now">What the printer said it is at afterwards; null when it is not known.</param>
public sealed record KeySoundChange(SettingChangeResult Result, KeySoundLevel? Before, KeySoundLevel? Now);

/// <param name="Before">What it was at just before, to come back to it; null when it is not known.</param>
/// <param name="Now">What the printer said it is at afterwards; null when it is not known.</param>
public sealed record ScreenLanguageChange(SettingChangeResult Result, string? Before, string? Now);

public enum SettingChangeResult
{
    /// <summary>The printer was read again: it is at the value asked for.</summary>
    Changed,

    /// <summary>The printer took it, and another of its values changed at the same time.</summary>
    ChangedWithOthers,

    /// <summary>It was sent, and the printer is not at the value asked for.</summary>
    NotTaken,

    /// <summary>The printer does not offer this value: nothing was sent.</summary>
    NotOffered,

    /// <summary>It was sent, and the printer could not be read again.</summary>
    Unverified,
}
