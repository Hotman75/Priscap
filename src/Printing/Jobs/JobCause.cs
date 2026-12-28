namespace PrinterApp.Printing.Jobs;

/// <summary>Why a job waits, or why it ended without its pages. In the words of the user, not of the printer.</summary>
public enum JobCause
{
    /// <summary>The printer gives a reason that says nothing precise.</summary>
    Other,

    /// <summary>It waits for a code, a button or an approval at the printer.</summary>
    WaitsAtPrinter,

    /// <summary>It is kept for later, or by someone who runs the printer.</summary>
    Held,

    PrinterStopped,

    /// <summary>The printer has other work before this one, or is not ready yet.</summary>
    WaitsForTurn,

    AccountRefused,
    LimitReached,
    DocumentUnreadable,
    FormatRefused,
    SettingsRefused,
    CanceledAtPrinter,
    StoppedByPrinter,
    Interrupted,
    TimedOut,

    /// <summary>The pages came out, but the printer noticed something.</summary>
    HadProblems,
}
