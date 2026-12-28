namespace PrinterApp.PrinterSim.Jobs;

/// <summary>Values of "job-state" (RFC 8011, section 5.3.7).</summary>
public enum JobState
{
    Pending = 3,
    Held = 4,
    Processing = 5,
    Stopped = 6,
    Canceled = 7,
    Aborted = 8,
    Completed = 9,
}
