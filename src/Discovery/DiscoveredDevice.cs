using System.Net;

namespace PrinterApp.Discovery;

/// <summary>A printer or a scanner, with everything it announces. Name, addresses and identifier are private data.</summary>
/// <param name="Uuid">What tells it from another device; null when it announces none.</param>
public sealed record DiscoveredDevice(
    string? Name,
    string? Model,
    Guid? Uuid,
    string? HostName,
    IReadOnlyList<IPAddress> Addresses,
    IReadOnlyList<DiscoveredService> Services)
{
    /// <summary>Private too. Few devices tell it, and only when they are asked over IPP.</summary>
    public string? SerialNumber { get; init; }

    /// <summary>Leaves out the private data, so that it cannot end in a log by accident.</summary>
    public override string ToString() => $"{Model} [{string.Join(", ", Services)}]";
}
