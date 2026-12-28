namespace PrinterApp.Discovery.Scan;

/// <summary>How gently the network is scanned. Values above the maximums are brought back to them.</summary>
public sealed record ScanOptions
{
    public const int MaximumRate = 50, MaximumParallelHosts = 32;

    /// <summary>New connections per second, all hosts together.</summary>
    public int Rate { get; init => field = Math.Clamp(value, 1, MaximumRate); } = 25;

    public int ParallelHosts { get; init => field = Math.Clamp(value, 1, MaximumParallelHosts); } = 16;
}
