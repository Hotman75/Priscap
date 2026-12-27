namespace PrinterApp.Bridge.Contract;

/// <summary>Everything that crosses the bridge between the core and the interface.</summary>
public static class BridgeContract
{
    public static readonly Command<Nothing, AppInfo> AppInfo = new("app.info");
    public static readonly Command<InterfaceFailure, Nothing> ReportFailure = new("app.reportFailure");
    public static readonly Command<Nothing, AppSettings> ReadSettings = new("settings.read");
    public static readonly Command<AppSettings, AppSettings> SaveSettings = new("settings.save");

    public static readonly Event<AppSettings> SettingsChanged = new("settings.changed");

    public static IReadOnlyList<CommandDescriptor> Commands { get; } = [AppInfo, ReportFailure, ReadSettings, SaveSettings];

    public static IReadOnlyList<EventDescriptor> Events { get; } = [SettingsChanged];
}
