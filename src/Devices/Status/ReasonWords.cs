namespace PrinterApp.Devices.Status;

/// <summary>
/// What each registered reason means for the user. The registry of IPP has hundreds of them, most made of a part and of an event
/// ("stapler-cover-open"): the event is enough, except for the parts that do not print.
/// </summary>
internal static class ReasonWords
{
    private static readonly Dictionary<string, ConditionKind> Exact = new(StringComparer.Ordinal)
    {
        ["media-empty"] = ConditionKind.PaperEmpty,
        ["media-needed"] = ConditionKind.PaperEmpty,
        ["media-path-input-empty"] = ConditionKind.PaperEmpty,
        ["media-low"] = ConditionKind.PaperLow,
        ["input-tray-missing"] = ConditionKind.TrayMissing,
        ["output-tray-missing"] = ConditionKind.TrayMissing,
        ["media-path-media-tray-missing"] = ConditionKind.TrayMissing,
        ["cover-open"] = ConditionKind.CoverOpen,
        ["door-open"] = ConditionKind.CoverOpen,
        ["interlock-open"] = ConditionKind.CoverOpen,
        ["marker-opened"] = ConditionKind.CoverOpen,
        ["subunit-opened"] = ConditionKind.CoverOpen,

        ["toner-empty"] = ConditionKind.SupplyEmpty,
        ["marker-supply-empty"] = ConditionKind.SupplyEmpty,
        ["marker-ink-empty"] = ConditionKind.SupplyEmpty,
        ["marker-print-ribbon-empty"] = ConditionKind.SupplyEmpty,
        ["material-empty"] = ConditionKind.SupplyEmpty,
        ["material-needed"] = ConditionKind.SupplyEmpty,
        ["toner-low"] = ConditionKind.SupplyLow,
        ["marker-supply-low"] = ConditionKind.SupplyLow,
        ["marker-supply-almost-empty"] = ConditionKind.SupplyLow,
        ["marker-ink-almost-empty"] = ConditionKind.SupplyLow,
        ["marker-print-ribbon-almost-empty"] = ConditionKind.SupplyLow,
        ["material-low"] = ConditionKind.SupplyLow,
        ["marker-supply-missing"] = ConditionKind.SupplyMissing,
        ["marker-supply-failure"] = ConditionKind.SupplyMissing,
        ["marker-ink-missing"] = ConditionKind.SupplyMissing,
        ["marker-print-ribbon-missing"] = ConditionKind.SupplyMissing,
        ["marker-toner-missing"] = ConditionKind.SupplyMissing,
        ["marker-toner-cartridge-missing"] = ConditionKind.SupplyMissing,
        ["marker-missing"] = ConditionKind.SupplyMissing,

        ["marker-waste-full"] = ConditionKind.WasteFull,
        ["marker-waste-ink-receptacle-full"] = ConditionKind.WasteFull,
        ["marker-waste-toner-receptacle-full"] = ConditionKind.WasteFull,
        ["marker-waste-almost-full"] = ConditionKind.WasteAlmostFull,
        ["marker-waste-ink-receptacle-almost-full"] = ConditionKind.WasteAlmostFull,
        ["marker-waste-toner-receptacle-almost-full"] = ConditionKind.WasteAlmostFull,
        ["marker-waste-missing"] = ConditionKind.WasteMissing,
        ["marker-waste-ink-receptacle-missing"] = ConditionKind.WasteMissing,
        ["marker-waste-toner-receptacle-missing"] = ConditionKind.WasteMissing,

        ["output-area-full"] = ConditionKind.OutputFull,
        ["media-path-output-full"] = ConditionKind.OutputFull,
        ["media-path-media-tray-full"] = ConditionKind.OutputFull,
        ["output-area-almost-full"] = ConditionKind.OutputAlmostFull,
        ["media-path-media-tray-almost-full"] = ConditionKind.OutputAlmostFull,

        ["input-cannot-feed-size-selected"] = ConditionKind.PaperMismatch,
        ["input-media-color-change"] = ConditionKind.PaperMismatch,
        ["input-media-form-parts-change"] = ConditionKind.PaperMismatch,
        ["input-media-size-change"] = ConditionKind.PaperMismatch,
        ["input-media-type-change"] = ConditionKind.PaperMismatch,
        ["input-media-weight-change"] = ConditionKind.PaperMismatch,
        ["media-path-cannot-duplex-media-selected"] = ConditionKind.PaperMismatch,
        ["input-manual-input-request"] = ConditionKind.SheetRequested,
        ["media-path-input-request"] = ConditionKind.SheetRequested,

        ["developer-low"] = ConditionKind.PartWorn,
        ["developer-empty"] = ConditionKind.PartWorn,
        ["marker-developer-almost-empty"] = ConditionKind.PartWorn,
        ["marker-developer-empty"] = ConditionKind.PartWorn,
        ["marker-developer-missing"] = ConditionKind.PartFailure,
        ["marker-cleaner-missing"] = ConditionKind.PartFailure,
        ["marker-fuser-missing"] = ConditionKind.PartFailure,
        ["marker-opc-missing"] = ConditionKind.PartFailure,
        ["input-pick-roller-missing"] = ConditionKind.PartFailure,
        ["media-path-pick-roller-missing"] = ConditionKind.PartFailure,

        ["fuser-over-temp"] = ConditionKind.TooHot,
        ["fuser-under-temp"] = ConditionKind.Preparing,
        ["media-drying"] = ConditionKind.Preparing,
        ["marker-adjusting-print-quality"] = ConditionKind.Preparing,
        ["subunit-cooling-down"] = ConditionKind.Preparing,
        ["power-up"] = ConditionKind.Preparing,
        ["testing"] = ConditionKind.Preparing,
        ["printer-manual-reset"] = ConditionKind.Preparing,
        ["printer-nms-reset"] = ConditionKind.Preparing,
        ["standby"] = ConditionKind.Asleep,
        ["suspend"] = ConditionKind.Asleep,
        ["hibernate"] = ConditionKind.Asleep,

        ["spool-area-full"] = ConditionKind.MemoryFull,
        ["interpreter-complex-page-encountered"] = ConditionKind.MemoryFull,
        ["interpreter-resource-unavailable"] = ConditionKind.MemoryFull,
        ["storage-full"] = ConditionKind.MemoryFull,

        ["paused"] = ConditionKind.Paused,
        ["moving-to-paused"] = ConditionKind.Paused,
        ["stopping"] = ConditionKind.Paused,
        ["deactivated"] = ConditionKind.Paused,
        ["hold-new-jobs"] = ConditionKind.HoldingJobs,
        ["shutdown"] = ConditionKind.ShuttingDown,
        ["power-down"] = ConditionKind.ShuttingDown,
        ["marker-turned-off"] = ConditionKind.PartFailure,
        ["offline"] = ConditionKind.Offline,
        ["marker-offline"] = ConditionKind.Offline,
        ["timed-out"] = ConditionKind.Offline,
        ["deleted"] = ConditionKind.Offline,
        ["wifi-not-configured"] = ConditionKind.WifiMissing,

        ["other"] = ConditionKind.Other,
        ["unknown"] = ConditionKind.Other,
        ["stopped-partly"] = ConditionKind.Other,
    };

    /// <summary>They tell a change or a normal state: there is nothing to say to the user.</summary>
    private static readonly HashSet<string> Silent = new(StringComparer.Ordinal)
    {
        "none", "alert-removal-of-binary-change-entry", "configuration-change", "connecting-to-device", "encrypted-job-attributes-requested",
        "identify-printer-requested", "interpreter-cartridge-added", "interpreter-cartridge-deleted", "interpreter-memory-decrease",
        "interpreter-memory-increase", "interpreter-resource-added", "interpreter-resource-deleted", "printer-ready-to-print", "resuming",
        "scan-media-path-input-empty", "scan-media-path-input-request", "scan-media-path-tray-almost-full",
        "fax-modem-missing", "fax-modem-turned-off", "fax-modem-life-almost-over", "fax-modem-life-over", "storage-almost-full",
    };

    private static readonly string[] SilentEvents =
        ["-added", "-removed", "-closed", "-turned-on", "-configuration-change", "-recoverable-storage"];

    /// <summary>What finishes the sheets. Without them, the printer still prints.</summary>
    private static readonly string[] Finishers =
    [
        "bander-", "binder-", "die-cutter-", "folder-", "imprinter-", "inserter-", "make-envelope-", "perforater-", "puncher-", "separation-cutter-",
        "sheet-rotator-", "slitter-", "stacker-", "stapler-", "stitcher-", "trimmer-", "wrapper-",
    ];

    private static readonly (string Event, ConditionKind Kind)[] FinisherEvents =
    [
        ("-almost-empty", ConditionKind.AccessoryLow),
        ("-almost-full", ConditionKind.AccessoryLow),
        ("-empty", ConditionKind.AccessoryEmpty),
        ("-full", ConditionKind.AccessoryFull),
        ("-missing", ConditionKind.AccessoryUnavailable),
        ("-offline", ConditionKind.AccessoryUnavailable),
        ("-turned-off", ConditionKind.AccessoryUnavailable),
        ("-opened", ConditionKind.CoverOpen),
    ];

    /// <summary>The feeder of the scanner. Its sheets are originals: nothing is wrong with the paper to print on.</summary>
    private const string ScanPath = "scan-media-path-";

    private static readonly (string Event, ConditionKind Kind)[] ScanEvents =
    [
        ("-jam", ConditionKind.ScanFeederBlocked),
        ("-feed-error", ConditionKind.ScanFeederBlocked),
        ("-pick-roller-failure", ConditionKind.ScanFeederBlocked),
    ];

    /// <summary>The first that fits wins.</summary>
    private static readonly (string Event, ConditionKind Kind)[] Events =
    [
        ("-cover-open", ConditionKind.CoverOpen),
        ("-interlock-open", ConditionKind.CoverOpen),
        ("-jam", ConditionKind.PaperJam),
        ("-feed-error", ConditionKind.FeedFailure),
        ("-pick-roller-failure", ConditionKind.FeedFailure),
        ("-life-almost-over", ConditionKind.PartWorn),
        ("-life-over", ConditionKind.PartWorn),
        ("-life-warn", ConditionKind.PartWorn),
        ("-near-eol", ConditionKind.PartWorn),
        ("-at-eol", ConditionKind.PartWorn),
        ("-near-limit", ConditionKind.PartWorn),
        ("-at-limit", ConditionKind.PartWorn),
        ("-memory-exhausted", ConditionKind.MemoryFull),
        ("-over-temperature", ConditionKind.TooHot),
        ("-temperature-high", ConditionKind.TooHot),
        ("-under-temperature", ConditionKind.Preparing),
        ("-temperature-low", ConditionKind.Preparing),
        ("-warming-up", ConditionKind.Preparing),
        ("-heating", ConditionKind.Preparing),
        ("-cooling", ConditionKind.Preparing),
        ("-power-saver", ConditionKind.Asleep),
        ("-resource-unavailable", ConditionKind.MemoryFull),
        ("-unrecoverable-storage-error", ConditionKind.PartFailure),
        ("-unrecoverable-storage", ConditionKind.PartFailure),
        ("-failure", ConditionKind.PartFailure),
    ];

    /// <summary>What is left for the scanner, the storage and the parts without a name.</summary>
    private static readonly (string Event, ConditionKind Kind)[] LastEvents =
    [
        ("-almost-empty", ConditionKind.PartWorn),
        ("-almost-full", ConditionKind.PartWorn),
        ("-tray-full", ConditionKind.OutputFull),
        ("-output-full", ConditionKind.OutputFull),
        ("-missing", ConditionKind.PartFailure),
        ("-offline", ConditionKind.PartFailure),
        ("-turned-off", ConditionKind.PartFailure),
        ("-empty", ConditionKind.PartFailure),
        ("-full", ConditionKind.PartFailure),
    ];

    /// <summary>These speak of what comes: whatever the printer adds, they never stop it.</summary>
    private static readonly string[] Forecasts =
        ["-almost-empty", "-almost-full", "-almost-over", "-near-limit", "-near-eol", "-life-warn", "media-low", "material-low", "marker-supply-low", "toner-low", "developer-low", "wifi-not-configured"];

    /// <param name="word">Without its severity.</param>
    /// <returns>Null when there is nothing to tell.</returns>
    public static ConditionKind? Meaning(string word)
    {
        if (Exact.TryGetValue(word, out var kind)) return kind;
        if (Silent.Contains(word) || SilentEvents.Any(e => EndsWith(word, e))) return null;
        if (Finishers.Any(f => word.StartsWith(f, StringComparison.Ordinal)) && Find(FinisherEvents, word) is { } finishing) return finishing;
        if (word.StartsWith(ScanPath, StringComparison.Ordinal) && Find(ScanEvents, word) is { } scanning) return scanning;
        return Find(Events, word) ?? Find(LastEvents, word) ?? ConditionKind.Other;
    }

    public static bool IsForecast(string word) => Forecasts.Any(e => EndsWith(word, e));

    private static ConditionKind? Find((string Event, ConditionKind Kind)[] events, string word)
    {
        foreach (var (name, kind) in events)
        {
            if (EndsWith(word, name)) return kind;
        }
        return null;
    }

    private static bool EndsWith(string word, string end) => word.EndsWith(end, StringComparison.Ordinal);
}
