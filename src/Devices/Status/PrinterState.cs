namespace PrinterApp.Devices.Status;

public enum PrinterState
{
    /// <summary>It answers, but not about its state.</summary>
    Unknown,

    Ready,
    Busy,

    /// <summary>It waits for someone: see the blocking condition.</summary>
    Stopped,

    /// <summary>It does not answer at all: switched off, asleep or away from the network.</summary>
    Unreachable,
}
