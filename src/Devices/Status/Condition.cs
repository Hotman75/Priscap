namespace PrinterApp.Devices.Status;

public enum ConditionKind
{
    /// <summary>The printer signals something without saying what, or in words of its own.</summary>
    Other,

    PaperEmpty,
    PaperLow,
    PaperJam,

    /// <summary>The sheet did not come in.</summary>
    FeedFailure,

    /// <summary>The sheets to scan are stuck, or do not come in.</summary>
    ScanFeederBlocked,

    /// <summary>The paper in the tray is not the one that was asked for.</summary>
    PaperMismatch,

    /// <summary>It waits for a sheet given by hand.</summary>
    SheetRequested,

    TrayMissing,
    CoverOpen,
    SupplyEmpty,
    SupplyLow,
    SupplyMissing,

    /// <summary>A cartridge is almost empty, and it prints nothing until somebody confirms on its screen.</summary>
    SupplyToConfirm,

    WasteFull,
    WasteAlmostFull,
    WasteMissing,
    OutputFull,
    OutputAlmostFull,
    PartWorn,
    PartFailure,
    TooHot,

    /// <summary>It warms up, cools down, cleans or tests itself.</summary>
    Preparing,

    Asleep,
    MemoryFull,

    /// <summary>Accessory: what staples, folds, punches or sorts the sheets.</summary>
    AccessoryLow,
    AccessoryEmpty,
    AccessoryFull,
    AccessoryUnavailable,

    Paused,

    /// <summary>It keeps the new jobs without printing them.</summary>
    HoldingJobs,

    ShuttingDown,
    Offline,
    WifiMissing,
}

public enum ConditionSeverity
{
    /// <summary>Good to know; nothing is prevented.</summary>
    Information,

    /// <summary>To be done soon.</summary>
    Attention,

    /// <summary>Nothing prints until it is solved.</summary>
    Blocking,
}

/// <summary>Something to tell about the printer.</summary>
/// <param name="Reason">The word of the printer, for the details and never as the message.</param>
public sealed record Condition(ConditionKind Kind, ConditionSeverity Severity, string Reason)
{
    /// <summary>False when the printer contradicts itself: to be worded as a possibility.</summary>
    public bool IsCertain { get; init; } = true;

    /// <summary>The trays or the supplies concerned, by their place in the lists of the status. Empty when unknown.</summary>
    public IReadOnlyList<int> Subjects { get; init; } = [];

    /// <summary>The printer itself offers to go on in spite of it, and the app can tell it to.</summary>
    public bool CanContinue { get; init; }

    public override string ToString() => $"{Kind} ({Severity}{(IsCertain ? "" : ", unsure")})";
}
