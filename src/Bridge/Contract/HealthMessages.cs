namespace PrinterApp.Bridge.Contract;

/// <summary>How a printer is. The causes come sorted, the most serious first.</summary>
/// <param name="AcceptsJobs">False when it says that it refuses new documents, even if it is ready.</param>
public sealed record PrinterHealth(
    HealthState State, IReadOnlyList<HealthCause> Causes, IReadOnlyList<PaperTray> Trays, IReadOnlyList<PrinterSupply> Supplies, bool AcceptsJobs = true);

/// <remarks>Checking: not asked yet. Unknown: it answers, without saying how it is.</remarks>
public enum HealthState { Checking, Ready, Busy, Stopped, Unreachable, Unknown }

/// <param name="IsCertain">False when the printer contradicts itself: to be worded as a possibility.</param>
/// <param name="Subjects">Places in the list of trays or of supplies.</param>
/// <param name="CanContinue">The printer offers to go on in spite of it, and the app can tell it to.</param>
/// <param name="Message">The words of the printer itself, for a cause that the app does not know.</param>
public sealed record HealthCause(HealthCauseKind Kind, HealthSeverity Severity, bool IsCertain, IReadOnlyList<int> Subjects, bool CanContinue = false, string? Message = null)
{
    /// <summary>Without the words of the printer, which may be private.</summary>
    public override string ToString() => $"{Kind} ({Severity}{(IsCertain ? "" : ", unsure")})";
}

public enum HealthSeverity { Information, Attention, Blocking }

public enum HealthCauseKind
{
    Other, PaperEmpty, PaperLow, PaperJam, FeedFailure, ScanFeederBlocked, PaperMismatch, SheetRequested, TrayMissing, CoverOpen,
    SupplyEmpty, SupplyLow, SupplyMissing, SupplyToConfirm, WasteFull, WasteAlmostFull, WasteMissing, OutputFull, OutputAlmostFull,
    PartWorn, PartFailure, TooHot, Preparing, Asleep, MemoryFull, AccessoryLow, AccessoryEmpty, AccessoryFull, AccessoryUnavailable,
    Paused, HoldingJobs, ShuttingDown, Offline, WifiMissing,
}

public sealed record PaperTray(string Name, PaperTrayState State, bool IsForPhotos);

public enum PaperTrayState { Unknown, Available, Empty, Unavailable }

/// <param name="Colors">In the form #RRGGBB.</param>
/// <param name="Percent">Null when the printer does not measure it.</param>
public sealed record PrinterSupply(string Name, PrinterSupplyKind Kind, IReadOnlyList<string> Colors, int? Percent, PrinterSupplyState State);

public enum PrinterSupplyKind { Other, Ink, Toner, Waste, Part, Drum }

public enum PrinterSupplyState { Unknown, Good, Low, Empty }
