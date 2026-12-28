namespace PrinterApp.Discovery;

/// <param name="Path">Without its first slash; null when it is not known.</param>
/// <param name="Text">What the device says about the service. Keys ignore case. May hold private data.</param>
public sealed record DiscoveredService(ServiceType Type, int Port, string? Path, IReadOnlyDictionary<string, string> Text)
{
    public static IReadOnlyDictionary<string, string> NoText { get; } = new Dictionary<string, string>();

    /// <summary>Leaves out the text, which may identify the device.</summary>
    public override string ToString() => $"{Type}:{Port}";
}
