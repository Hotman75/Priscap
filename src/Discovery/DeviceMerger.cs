namespace PrinterApp.Discovery;

/// <summary>
/// Turns sightings into devices. The UUID decides; a sighting without one goes to the device of the
/// same host, unless it can only belong to another. The result does not depend on the order of arrival,
/// apart from the order of the list.
/// </summary>
public static class DeviceMerger
{
    public static IReadOnlyList<DiscoveredDevice> Merge(IEnumerable<Sighting> sightings)
    {
        var all = sightings.ToList();
        var devices = all.Where(s => s.Uuid is not null).GroupBy(s => s.Uuid).Select(g => new DeviceDraft(g)).ToList();
        foreach (var sighting in all.Where(s => s.Uuid is null).Order(AnonymousOrder.Instance))
        {
            if (Owner(devices, sighting) is { } owner) owner.Add(sighting);
            else devices.Add(new DeviceDraft([sighting]));
        }
        return [.. devices.Select(d => d.Build())];
    }

    private static DeviceDraft? Owner(IEnumerable<DeviceDraft> devices, Sighting sighting)
    {
        var candidates = devices.Where(d => d.SharesHost(sighting) && !d.Excludes(sighting)).ToList();
        if (candidates.Count < 2) return candidates.SingleOrDefault();
        // Several devices behind one address: only a clear sign decides.
        return Only(candidates, d => d.Announces(sighting.Service)) ?? Only(candidates, d => d.IsNamed(sighting.Name));
    }

    private static DeviceDraft? Only(IEnumerable<DeviceDraft> devices, Func<DeviceDraft, bool> condition) =>
        devices.Where(condition).Take(2).ToList() is [var only] ? only : null;

    private sealed class AnonymousOrder : IComparer<Sighting>
    {
        public static AnonymousOrder Instance { get; } = new();

        /// <summary>The best described first: the others then find where they belong.</summary>
        public int Compare(Sighting? x, Sighting? y) => Key(x!).CompareTo(Key(y!));

        private static (ServiceType, int, bool, string?, string?, string?, string?) Key(Sighting s) =>
            (s.Service.Type, s.Service.Port, s.Service.Path is null, s.Service.Path, s.Name, s.HostName, s.Addresses.Count > 0 ? s.Addresses[0].ToString() : null);
    }
}
