namespace PrinterApp.Bridge.Contract;

public enum ScanSourceChoice { Glass, Feeder, FeederTwoSided }

public enum ScanContentChoice { Document, Photo }

public enum ScanColorChoice { Color, Gray }

/// <summary>"Automatic" is the usual sheet of the country for a document, and all that the source sees for a photo.</summary>
public enum ScanSizeChoice { Automatic, A4, Letter, Whole }

/// <param name="Resolutions">In dots per inch, from the lowest. Empty when the scanner does not tell.</param>
public sealed record ScanSourceOffer(ScanSourceChoice Source, IReadOnlyList<int> Resolutions, IReadOnlyList<ScanColorChoice> Colors);

/// <summary>What the scanner lets the user choose, and what to start from.</summary>
public sealed record ScanOffer(IReadOnlyList<ScanSourceOffer> Sources, ScanChoices Defaults);

/// <param name="Source">Null for the feeder when it holds sheets, the glass otherwise.</param>
public sealed record ScanChoices(ScanSourceChoice? Source, ScanContentChoice Content, ScanColorChoice Color, int Resolution, ScanSizeChoice Size);

/// <summary>"Unknown" when there is no feeder, or when the scanner does not answer.</summary>
public enum FeederContent { Unknown, Empty, Loaded, Blocked }

public sealed record ScanFeeder(FeederContent Content);

/// <summary>The new pages go after those already on the desk.</summary>
/// <param name="DocumentName">Used when the desk is empty.</param>
public sealed record ScanOrder(PageDesk Desk, string PrinterId, ScanChoices Choices, string DocumentName);

public enum ScanStage { Scanning, Stopping, Done, Stopped, Failed }

public enum ScanProblem
{
    Unreachable, CertificateRefused, ContactLost, NotStarted, Busy, FeederEmpty, FeederJam, FeederMisfeed, FeederOpen, StoppedOnDevice, SheetsLeft,
    NotAllowed, SettingsRefused, UnreadablePage, Failed, StorageFailed, Unexpected,
}

/// <param name="Source">The one really used.</param>
/// <param name="PagesRead">By this scan. They are on the desk, however it ends.</param>
/// <param name="Problem">Only when the stage is "failed".</param>
/// <param name="Code">The word of the scanner, for the details.</param>
/// <param name="FeederIncidents">When the feeder failed: how many times it did lately, this one included. Otherwise zero.</param>
public sealed record ScanRun(
    string Id, PageDesk Desk, string PrinterId, string PrinterName, ScanSourceChoice Source, ScanStage Stage, int PagesRead, ScanProblem? Problem, string? Code, int FeederIncidents);

/// <param name="Runs">For each desk, its scan in progress, or its last one until it is dismissed. One at most is in progress.</param>
public sealed record ScanActivity(IReadOnlyList<ScanRun> Runs);
