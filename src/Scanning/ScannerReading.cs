namespace PrinterApp.Scanning;

public enum FeederState
{
    /// <summary>There is no feeder, or it says nothing the app knows.</summary>
    Unknown,
    Empty,
    Loaded,
    Jammed,

    /// <summary>Several sheets were taken together, or one was not taken well.</summary>
    Misfed,
    Open,
}

/// <param name="State">Null when the scanner says nothing the app knows.</param>
/// <param name="FeederCode">The word of the scanner, for the details and never as the message.</param>
public sealed record ScannerReading(ScannerState? State, FeederState Feeder, string? FeederCode = null)
{
    public static ScannerReading Silent { get; } = new(null, FeederState.Unknown);
}

public enum ScannerState
{
    Idle,
    Busy,

    /// <summary>It needs somebody.</summary>
    Stopped,
}
