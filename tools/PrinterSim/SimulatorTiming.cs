namespace PrinterApp.PrinterSim;

/// <summary>How long things take. Tests shorten it; the default is close to a real device.</summary>
public sealed record SimulatorTiming
{
    /// <summary>Time to print a page; null for the speed of the model.</summary>
    public TimeSpan? PrintedPage { get; init; }

    /// <summary>Time to scan a page; null for the speed of the model.</summary>
    public TimeSpan? ScannedPage { get; init; }

    /// <summary>After this silence, a job left open is printed with what it has received.</summary>
    public TimeSpan OpenJob { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>After this silence, a scan is abandoned.</summary>
    public TimeSpan ForgottenScan { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long a device that comes back tries to open its port again.</summary>
    public TimeSpan ReopenedPort { get; init; } = TimeSpan.FromSeconds(5);
}
