namespace PrinterApp.Scanning;

public enum ScanError
{
    /// <summary>The scanner could not be reached: nothing was scanned.</summary>
    Unreachable,

    /// <summary>Its secure connection was not accepted: nothing was scanned.</summary>
    CertificateRefused,

    /// <summary>It stopped answering during the scan.</summary>
    ContactLost,

    /// <summary>It answers, but never said that it started: nothing was scanned.</summary>
    NotStarted,

    /// <summary>It is doing something else: trying again later may work.</summary>
    Busy,

    FeederEmpty,
    FeederJam,
    FeederMisfeed,
    FeederOpen,

    /// <summary>Somebody stopped the scan on the device itself.</summary>
    StoppedOnDevice,

    /// <summary>It says that it is done, with sheets still in the feeder.</summary>
    SheetsLeft,

    /// <summary>It asks for an authorization.</summary>
    NotAllowed,

    SettingsRefused,

    /// <summary>What it sent is not a picture, or is too large.</summary>
    UnreadablePage,

    /// <summary>Any other failure.</summary>
    Failed,
}

public sealed class ScanException(ScanError error, Exception? inner = null) : Exception($"The scan failed: {error}.", inner)
{
    public ScanError Error { get; } = error;

    /// <summary>The code of the scanner, for the details and never as the message.</summary>
    public string? Code { get; init; }
}
