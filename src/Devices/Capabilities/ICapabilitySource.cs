namespace PrinterApp.Devices.Capabilities;

/// <summary>One way of knowing what a device can do. Only reads.</summary>
public interface ICapabilitySource
{
    CapabilitySource Kind { get; }

    /// <returns>Null when the device did not answer, or not in an understandable way: what was known stays true.</returns>
    Task<IReadOnlyList<Capability>?> ReadAsync(CancellationToken cancellationToken);
}
