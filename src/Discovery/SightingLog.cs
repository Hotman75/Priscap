namespace PrinterApp.Discovery;

/// <summary>
/// The latest sighting of each service, for each source. Beyond a fixed number of services, a source
/// can only update those it already gave.
/// </summary>
internal sealed class SightingLog
{
    public const int MaximumPerSource = 1000;

    private readonly Dictionary<(int Source, object Key), Sighting> _latest = [];
    private readonly Dictionary<int, int> _counts = [];

    /// <summary>In the order in which the services were first seen.</summary>
    public IReadOnlyCollection<Sighting> Sightings => _latest.Values;

    /// <returns>False when there is no room left for this service.</returns>
    public bool Add(int source, Sighting sighting)
    {
        var key = (source, sighting.Key ?? Place(sighting));
        if (!_latest.ContainsKey(key))
        {
            var count = _counts.GetValueOrDefault(source);
            if (count >= MaximumPerSource) return false;
            _counts[source] = count + 1;
        }
        _latest[key] = sighting;
        return true;
    }

    private static object Place(Sighting sighting) =>
        (sighting.Service.Type, sighting.Service.Port, sighting.Service.Path, sighting.HostName, sighting.Addresses.Count > 0 ? sighting.Addresses[0] : null);
}
