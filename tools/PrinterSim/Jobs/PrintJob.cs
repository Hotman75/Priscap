using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Jobs;

/// <summary>A job at one moment: the queue replaces it at each change. Times are in seconds since the printer started.</summary>
public sealed record PrintJob(int Id, string Name, string UserName, IppAttributes Attributes, int CreatedAt)
{
    public JobState State { get; init; } = JobState.Pending;

    public IReadOnlyList<string> Reasons { get; init; } = ["job-incoming"];

    public string Format { get; init; } = "application/octet-stream";

    /// <summary>Emptied once the job is finished.</summary>
    public ReadOnlyMemory<byte> Document { get; init; }

    public int DocumentLength { get; init; }

    /// <summary>No other document is expected.</summary>
    public bool IsClosed { get; init; }

    public int Impressions { get; init; }

    public int ImpressionsCompleted { get; init; }

    public int? StartedAt { get; init; }

    public int? FinishedAt { get; init; }

    public bool IsFinished => State >= JobState.Canceled;
}
