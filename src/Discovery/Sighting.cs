using System.Net;

namespace PrinterApp.Discovery;

/// <summary>One service, seen on one host by one source. Several sightings make a <see cref="DiscoveredDevice"/>.</summary>
public sealed record Sighting(DiscoveredService Service, IReadOnlyList<IPAddress> Addresses)
{
    /// <summary>
    /// Tells its source which announcement this is: a later sighting with the same key replaces it, even
    /// if the port or the address changed. When null, the place of the service is what identifies it.
    /// </summary>
    public object? Key { get; init; }

    public string? HostName { get; init; }

    public string? Name { get; init; }

    public string? Model { get; init; }

    public Guid? Uuid { get; init; }

    public string? SerialNumber { get; init; }

    /// <summary>Leaves out the addresses and the identifiers, which are private.</summary>
    public override string ToString() => $"{Service} {Model}";
}
