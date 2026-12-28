namespace PrinterApp.Devices.Status;

public enum ConditionKind
{
    /// <summary>The printer signals something without saying what, or in words of its own.</summary>
    Other,

    PaperEmpty,
    PaperLow,
    PaperJam,
    TrayMissing,
    CoverOpen,
    SupplyEmpty,
    SupplyLow,
    SupplyMissing,
    WasteFull,
    WasteAlmostFull,
    OutputFull,
    OutputAlmostFull,
    PartWorn,
    Paused,
    ShuttingDown,
    Offline,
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

    public override string ToString() => $"{Kind} ({Severity}{(IsCertain ? "" : ", unsure")})";
}
