namespace PrinterApp.Devices.Capabilities;

/// <summary>How far it can be trusted, from the least to the most.</summary>
public enum CapabilityEvidence
{
    Unknown,

    /// <summary>The device says so.</summary>
    Announced,

    /// <summary>Someone else saw it on the same model.</summary>
    Reported,

    /// <summary>The device accepted it in a trial without printing.</summary>
    Validated,

    /// <summary>Seen on this device.</summary>
    Measured,

    /// <summary>Seen not to work on this device, whatever it says.</summary>
    Refuted,
}
