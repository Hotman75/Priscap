namespace PrinterApp.Bridge.Contract;

public enum ColorChoice { Color, BlackAndWhite, BlackInkOnly, ColorInksOnly }

public enum SidesChoice { OneSided, TwoSidedLongEdge, TwoSidedShortEdge }

public enum QualityChoice { Draft, Normal, High }

/// <summary>How much ink or toner is held back on filled areas and pictures. Text keeps its own.</summary>
/// <remarks>The first value is the default: older settings do not hold this choice.</remarks>
public enum InkSavingChoice { None, Balanced, Strong }

public enum OrientationChoice { Automatic, Portrait, Landscape }

public enum ScalingChoice { Fit, ShrinkToFit, ActualSize, Fill, Custom }

/// <summary>How sure the app is that a setting does what it says.</summary>
public enum ProofLevel { Unverified, Announced, Reported, Measured }

/// <param name="Id">The standard name, such as "iso_a4_210x297mm".</param>
/// <param name="Width">In millimeters, the sheet held upright.</param>
public sealed record PaperSize(string Id, double Width, double Height);

public sealed record ColorOffer(ColorChoice Color, ProofLevel Proof);

/// <summary>What the printer lets the user choose, and what to start from.</summary>
/// <param name="PaperTypes">IPP keywords.</param>
/// <param name="Trays">IPP keywords, without the automatic choice.</param>
public sealed record PrintOffer(
    IReadOnlyList<PaperSize> Papers, IReadOnlyList<string> PaperTypes, IReadOnlyList<string> Trays,
    IReadOnlyList<ColorOffer> Colors, IReadOnlyList<SidesChoice> Sides, IReadOnlyList<QualityChoice> Qualities,
    int MostCopies, bool CanPrintBorderless, IReadOnlyList<int> PagesPerSheet, PrintChoices Defaults);

/// <param name="Tray">Null lets the printer choose.</param>
/// <param name="Pages">Such as "1-3, 8". Empty for the whole document.</param>
/// <param name="ScalePercent">Only used with the custom scaling.</param>
/// <param name="InkSaving">Without effect on photo paper.</param>
public sealed record PrintChoices(
    string Paper, string PaperType, string? Tray, ColorChoice Color, SidesChoice Sides, QualityChoice Quality,
    int Copies, bool IsCollated, string Pages, int PagesPerSheet, OrientationChoice Orientation,
    ScalingChoice Scaling, int ScalePercent, bool IsBorderless, InkSavingChoice InkSaving);

public sealed record PrintRequest(string DocumentId, string PrinterId, PrintChoices Choices);

/// <param name="Front">The address of the picture.</param>
/// <param name="IsSideways">The pages lie on their left side: the sheet reads upright after a quarter turn clockwise.</param>
public sealed record PreviewSheet(string Front, string? Back, bool IsSideways);

/// <param name="Sheets">Of one copy.</param>
/// <param name="PageCount">Pages of the document in one copy.</param>
/// <param name="Adapted">Settings that this printer cannot follow with the others, and that the app changed.</param>
/// <param name="IsOneJob">The printer gets everything at once, rather than each side on its own.</param>
public sealed record PrintPreview(
    double SheetWidth, double SheetHeight, IReadOnlyList<PreviewSheet> Sheets, int PageCount,
    IReadOnlyList<PrintSettingKind> Adapted, ProofLevel ColorProof, bool IsOneJob);

/// <param name="Sheet">Of the preview, counted from 0.</param>
public sealed record InkGainRequest(PrintRequest Print, int Sheet);

/// <param name="Percent">Estimated share of the ink of the sheet that the chosen saving holds back. Null when it holds nothing back, as on photo paper.</param>
public sealed record InkGainAnswer(int? Percent);

public enum PrintSettingKind { Other, Copies, Sides, PaperSize, PaperType, Tray, Margins, Quality, Color, Resolution }

/// <param name="IgnoresWarnings">The user has read them and wants to print all the same.</param>
public sealed record PrintOrder(PrintRequest Print, bool IgnoresWarnings);

/// <param name="Obstacles">What would hold the job, when it was not started.</param>
/// <param name="Ignored">Settings that the printer says it would not follow.</param>
public sealed record PrintAnswer(bool IsStarted, PrinterHealth? Obstacles, IReadOnlyList<PrintSettingKind> Ignored);

/// <param name="Run">The job in progress, or the last one until it is dismissed.</param>
public sealed record PrintActivity(PrintRun? Run);

/// <param name="Sent">Sides sent so far, all copies included. The printed ones are counted in sides too.</param>
/// <param name="PagesToPrint">Pages of the document, all copies included. Differs from the sides when a side holds several pages, or none.</param>
/// <param name="IsHandedOver">The printer has everything: it finishes even if the app is closed.</param>
/// <param name="Cause">Why the job waits, stopped or failed, as told by the printer.</param>
/// <param name="Failure">Only when the stage is "failed".</param>
public sealed record PrintRun(
    string Id, string DocumentName, string PrinterId, string PrinterName, PrintStage Stage,
    int Sent, int ToSend, int Printed, int ToPrint, int PagesToPrint, bool IsHandedOver, JobCauseKind? Cause, PrintFailure? Failure, IReadOnlyList<PrintSettingKind> Ignored);

/// <summary>"Unknown" is an end: the printer no longer says what became of the job.</summary>
public enum PrintStage { Sending, Waiting, Printing, Stopped, Canceling, Completed, Canceled, Aborted, Unknown, Failed }

public enum JobCauseKind
{
    Other, WaitsAtPrinter, Held, PrinterStopped, WaitsForTurn, AccountRefused, LimitReached, DocumentUnreadable, FormatRefused,
    SettingsRefused, CanceledAtPrinter, StoppedByPrinter, Interrupted, TimedOut, HadProblems,
}

public enum PrintFailure
{
    Unreachable, ContactLost, Busy, NotAccepting, NotAllowed, FormatRefused, SettingsRefused, Refused, DocumentUnreadable, Unexpected,
}
