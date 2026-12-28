namespace PrinterApp.Bridge.Contract;

/// <summary>Everything that crosses the bridge between the core and the interface.</summary>
public static class BridgeContract
{
    public static readonly Command<Nothing, AppInfo> AppInfo = new("app.info");
    public static readonly Command<InterfaceFailure, Nothing> ReportFailure = new("app.reportFailure");
    public static readonly Command<Nothing, AppSettings> ReadSettings = new("settings.read");
    public static readonly Command<AppSettings, AppSettings> SaveSettings = new("settings.save");

    public static readonly Command<Nothing, PrinterList> ReadPrinters = new("printers.read");
    public static readonly Command<PrinterReference, Nothing> SelectPrinter = new("printers.select");
    public static readonly Command<PrinterReference, Nothing> RefreshPrinter = new("printers.refresh");
    /// <summary>Asks again what the printer can do.</summary>
    public static readonly Command<PrinterReference, Nothing> ExaminePrinter = new("printers.examine");
    /// <summary>Makes the printer ring or blink.</summary>
    public static readonly Command<PrinterReference, Nothing> IdentifyPrinter = new("printers.identify");
    public static readonly Command<PrinterRenaming, Nothing> RenamePrinter = new("printers.rename");
    public static readonly Command<PrinterReference, Nothing> RemovePrinter = new("printers.remove");
    public static readonly Command<PrinterReference, PrinterReference> AddFoundPrinter = new("printers.addFound");
    public static readonly Command<TypedAddress, PrinterReference> AddPrinterAt = new("printers.addAt");
    public static readonly Command<SearchRequest, Nothing> StartSearch = new("search.start");
    public static readonly Command<Nothing, Nothing> StopSearch = new("search.stop");
    public static readonly Command<Nothing, SearchProgress> ReadSearch = new("search.read");

    public static readonly Event<AppSettings> SettingsChanged = new("settings.changed");
    public static readonly Event<PrinterList> PrintersChanged = new("printers.changed");
    /// <summary>The printer had moved to another address.</summary>
    public static readonly Event<PrinterReference> PrinterFoundAgain = new("printers.foundAgain");
    public static readonly Event<SearchProgress> SearchChanged = new("search.changed");

    public static IReadOnlyList<CommandDescriptor> Commands { get; } =
    [
        AppInfo, ReportFailure, ReadSettings, SaveSettings,
        ReadPrinters, SelectPrinter, RefreshPrinter, ExaminePrinter, IdentifyPrinter, RenamePrinter, RemovePrinter, AddFoundPrinter, AddPrinterAt,
        StartSearch, StopSearch, ReadSearch,
    ];

    public static IReadOnlyList<EventDescriptor> Events { get; } = [SettingsChanged, PrintersChanged, PrinterFoundAgain, SearchChanged];
}
