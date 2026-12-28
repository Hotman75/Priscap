namespace PrinterApp.PrinterSim.Scanning;

internal enum ScanJobState
{
    Processing,
    Completed,
    Canceled,
    Aborted,
}

/// <summary>A scan at one moment: the queue replaces it at each change. Times are ticks of the stopwatch.</summary>
internal sealed record ScanJob(string Id, ScanSettings Settings, int PageCount, long CreatedAt)
{
    public ScanJobState State { get; init; }

    public int PagesDelivered { get; init; }

    /// <summary>When the next page will have been scanned.</summary>
    public long ReadyAt { get; init; }

    /// <summary>The last request of the client.</summary>
    public long LastSeen { get; init; } = CreatedAt;
}
