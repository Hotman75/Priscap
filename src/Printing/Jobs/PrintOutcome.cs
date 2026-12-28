using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Jobs;

public enum PrintResult
{
    Completed,
    Canceled,

    /// <summary>The printer gave up.</summary>
    Aborted,

    /// <summary>The printer took the job, then forgot it or did not say how it ended.</summary>
    Unknown,
}

/// <param name="Printed">Sides that came out, as far as the printer says.</param>
/// <param name="Reasons">The words of the printer about the end of the job.</param>
public sealed record PrintOutcome(PrintResult Result, int Printed, IReadOnlyList<string> Reasons)
{
    /// <summary>The settings the printer said it left aside or replaced when it took the job.</summary>
    public IReadOnlyList<PrintSetting> Ignored { get; init; } = [];
}
