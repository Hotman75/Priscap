namespace PrinterApp.Bridge.Contract;

/// <param name="IconUrl">Internal address of the icon, served by the content channel.</param>
public sealed record AppInfo(string Name, string Version, string RepositoryUrl, string IconUrl);

/// <param name="Details">Error of the interface, for the local log only.</param>
public sealed record InterfaceFailure(string Details);

/// <remarks>The first value of a choice is its default: older files do not hold the newer choices.</remarks>
public enum ThemeChoice { System, Light, Dark }

public enum LanguageChoice { System, English, French }

/// <summary>Whether the app may look for its new versions alone.</summary>
public enum UpdateCheckChoice { Daily, Never }

/// <param name="InkSaving">What each print starts from.</param>
public sealed record AppSettings(ThemeChoice Theme, LanguageChoice Language, InkSavingChoice InkSaving, UpdateCheckChoice UpdateChecks)
{
    public static AppSettings Default { get; } = new(ThemeChoice.System, LanguageChoice.System, InkSavingChoice.None, UpdateCheckChoice.Daily);
}
