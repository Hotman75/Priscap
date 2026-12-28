namespace PrinterApp.Devices.Capabilities;

/// <summary>Something a device can do, according to one source. Never holds private data.</summary>
/// <param name="Id">One of <see cref="CapabilityIds"/>. Kept in files: never renamed.</param>
/// <param name="Values">In the words of the source, for example "600x600dpi" or "1-99".</param>
/// <param name="Firmware">The version in place at that time, when the device tells it.</param>
public sealed record Capability(
    string Id,
    IReadOnlyList<string> Values,
    CapabilitySource Source,
    CapabilityEvidence Evidence,
    DateTimeOffset SeenAt,
    string? Firmware = null)
{
    /// <summary>What was seen on the device itself wins over all that is said.</summary>
    internal int Strength => Evidence is CapabilityEvidence.Refuted ? (int)CapabilityEvidence.Measured : (int)Evidence;

    public override string ToString() => $"{Id}={string.Join(",", Values)} ({Source}, {Evidence})";
}
