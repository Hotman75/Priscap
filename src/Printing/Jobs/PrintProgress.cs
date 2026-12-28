namespace PrinterApp.Printing.Jobs;

public enum PrintPhase
{
    /// <summary>The pages are leaving for the printer, which prints none yet.</summary>
    Sending,

    /// <summary>The printer has the job and has not started it.</summary>
    Waiting,

    Printing,

    /// <summary>The printer stopped in the middle, most often until somebody acts on it.</summary>
    Stopped,

    Canceling,
}

/// <param name="Sent">Sides sent, out of <paramref name="ToSend"/>.</param>
/// <param name="Printed">Sides that came out, as far as the printer says, out of <paramref name="ToPrint"/>.</param>
/// <param name="Reasons">The words of the printer about the job.</param>
public sealed record PrintProgress(PrintPhase Phase, int Sent, int ToSend, int Printed, int ToPrint, IReadOnlyList<string> Reasons)
{
    /// <summary>The printer has all the documents and answered to the last one: it can finish alone.</summary>
    public bool IsHandedOver { get; init; }

    /// <summary>The printer works on a job, even while the rest of the pages are still leaving.</summary>
    public bool IsRunning { get; init; }

    /// <summary>The printer has told where a job stands. Some say nothing until they have it whole.</summary>
    public bool IsJobKnown { get; init; }

    /// <summary>The printer stopped for want of paper, and for nothing else.</summary>
    public bool WaitsForPaper { get; init; }
}
