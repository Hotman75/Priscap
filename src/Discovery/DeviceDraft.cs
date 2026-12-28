using System.Net;

namespace PrinterApp.Discovery;

/// <summary>The sightings gathered so far for one device.</summary>
internal sealed class DeviceDraft
{
    private readonly List<Sighting> _sightings = [];
    private readonly HashSet<string> _hostNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<IPAddress> _addresses = [];

    public DeviceDraft(IEnumerable<Sighting> sightings)
    {
        foreach (var sighting in sightings) Add(sighting);
    }

    public void Add(Sighting sighting)
    {
        _sightings.Add(sighting);
        if (sighting.HostName is not null) _hostNames.Add(sighting.HostName);
        _addresses.UnionWith(sighting.Addresses);
    }

    public bool SharesHost(Sighting sighting) =>
        (sighting.HostName is not null && _hostNames.Contains(sighting.HostName)) || sighting.Addresses.Any(_addresses.Contains);

    /// <summary>
    /// A device offers a kind of service on one port: elsewhere on the host, it is another device. Except
    /// between the usual ports, where many printers answer without announcing it.
    /// </summary>
    public bool Excludes(Sighting sighting) =>
        _sightings.Any(s => s.Service.Type == sighting.Service.Type) && !Announces(sighting.Service)
        && !_sightings.Any(s => UsualPorts.LeadToSameDevice(s.Service, sighting.Service));

    public bool Announces(DiscoveredService service) => _sightings.Any(s =>
        (s.Service.Type, s.Service.Port) == (service.Type, service.Port)
        && (DevicePaths.LeadToSameDevice(s.Service.Path, service.Path)));

    public bool IsNamed(string? name) => name is not null && _sightings.Any(s => s.Name == name);

    public DiscoveredDevice Build()
    {
        var ordered = _sightings.OrderBy(s => s.Service.Type).ToList();
        return new(
            ordered.Select(s => s.Name).FirstOrDefault(n => n is not null),
            ordered.Select(s => s.Model).FirstOrDefault(m => m is not null),
            ordered.Select(s => s.Uuid).FirstOrDefault(u => u is not null),
            ordered.Select(s => s.HostName).FirstOrDefault(h => h is not null),
            [.. _addresses.OrderBy(a => a.AddressFamily).ThenBy(a => a.ToString(), StringComparer.Ordinal)],
            [.. ordered.Select(s => s.Service).GroupBy(s => (s.Type, s.Port)).SelectMany(Distinct)])
        {
            SerialNumber = ordered.Select(s => s.SerialNumber).FirstOrDefault(s => s is not null),
        };
    }

    /// <summary>One entry per path, with the best description; an unknown path adds nothing to a known one.</summary>
    private static IEnumerable<DiscoveredService> Distinct(IEnumerable<DiscoveredService> samePort)
    {
        var paths = samePort.GroupBy(s => s.Path).Select(g => g.MaxBy(s => s.Text.Count)!).ToList();
        return paths.Count > 1 ? paths.Where(s => s.Path is not null) : paths;
    }
}
