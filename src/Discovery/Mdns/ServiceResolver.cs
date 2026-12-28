using System.Net;

namespace PrinterApp.Discovery.Mdns;

/// <summary>
/// Puts together the records received in one conversation. A service is known once its place, its text
/// and an address of its host are; what is missing is asked for. Never keeps more than a fixed number
/// of names, and never asks more than a fixed number of questions, whatever the devices say.
/// </summary>
/// <param name="locate">Gives the usable form of an announced address, or null when it must be ignored.</param>
internal sealed class ServiceResolver(Func<IPAddress, IPAddress?> locate)
{
    /// <summary>In addition to those that start the round.</summary>
    public const int MaximumQuestionsPerRound = 60;

    private const int MaximumNames = 1000, MaximumAddressesPerHost = 16;

    private readonly Dictionary<DnsName, ServiceType> _instances = [];
    private readonly Dictionary<DnsName, DnsService> _places = [];
    private readonly Dictionary<DnsName, IReadOnlyDictionary<string, string>> _texts = [];
    private readonly Dictionary<DnsName, HashSet<IPAddress>> _hosts = [];
    private readonly Dictionary<DnsName, (DnsService, object, int)> _given = [];
    private readonly HashSet<DnsQuestion> _asked = [];
    private readonly Dictionary<DnsQuestion, int> _attempts = [];

    /// <summary>What starts a round: which services exist.</summary>
    public IEnumerable<DnsQuestion> StartRound()
    {
        _asked.Clear();
        return MdnsServiceTypes.All.Keys.Select(t => new DnsQuestion(t, DnsRecordType.Ptr));
    }

    /// <summary>
    /// The next thing the devices did not say by themselves, or null when there is nothing more to ask in
    /// this round. What was asked the least comes first: names that never answer do not hide the others.
    /// </summary>
    public DnsQuestion? Next()
    {
        if (_asked.Count >= MaximumQuestionsPerRound) return null;
        if (Missing().Where(q => !_asked.Contains(q)).MinBy(q => _attempts.GetValueOrDefault(q)) is not { } next) return null;
        _asked.Add(next);
        _attempts[next] = _attempts.GetValueOrDefault(next) + 1;
        return next;
    }

    private IEnumerable<DnsQuestion> Missing()
    {
        foreach (var instance in _instances.Keys)
        {
            if (!_texts.ContainsKey(instance)) yield return new(instance, DnsRecordType.Txt);
            if (!_places.TryGetValue(instance, out var place)) yield return new(instance, DnsRecordType.Srv);
            else if (!_hosts.ContainsKey(place.Target))
            {
                yield return new(place.Target, DnsRecordType.A);
                yield return new(place.Target, DnsRecordType.Aaaa);
            }
        }
    }

    /// <returns>The services that are now known, or known better.</returns>
    public IReadOnlyList<Sighting> Add(DnsMessage message)
    {
        foreach (var record in message.Records.Where(r => r.Ttl > 0)) Add(record);
        var found = new List<Sighting>();
        foreach (var (instance, type) in _instances)
        {
            if (!_places.TryGetValue(instance, out var place) || !_texts.TryGetValue(instance, out var text)) continue;
            if (!_hosts.TryGetValue(place.Target, out var addresses)) continue;
            var state = (place, (object)text, addresses.Count);
            if (_given.TryGetValue(instance, out var given) && given == state) continue;
            _given[instance] = state;
            found.Add(Describe(instance, type, place, text, addresses));
        }
        return found;
    }

    private void Add(DnsRecord record)
    {
        switch (record.Data)
        {
            case DnsPointer pointer when MdnsServiceTypes.All.TryGetValue(record.Name, out var type) && pointer.Target.IsUnder(record.Name):
                Keep(_instances, pointer.Target, type);
                break;
            case DnsService service when service.Port > 0:
                if (!_places.TryGetValue(record.Name, out var known) || known != service) Keep(_places, record.Name, service);
                break;
            case DnsText text:
                var pairs = ServiceText.Read(text);
                if (!_texts.TryGetValue(record.Name, out var previous) || !Same(previous, pairs)) Keep(_texts, record.Name, pairs);
                break;
            case DnsAddress address when locate(address.Address) is { } usable:
                if (!_hosts.ContainsKey(record.Name)) Keep(_hosts, record.Name, []);
                if (_hosts.TryGetValue(record.Name, out var addresses) && addresses.Count < MaximumAddressesPerHost) addresses.Add(usable);
                break;
        }
    }

    private static void Keep<T>(Dictionary<DnsName, T> names, DnsName name, T value)
    {
        if (names.Count < MaximumNames || names.ContainsKey(name)) names[name] = value;
    }

    private static bool Same(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var value) && value == p.Value);

    private Sighting Describe(
        DnsName instance, ServiceType type, DnsService place, IReadOnlyDictionary<string, string> text, IEnumerable<IPAddress> addresses) =>
        new(new(type, place.Port, ServiceText.Path(text), text), [.. addresses])
        {
            Key = (this, instance),
            HostName = place.Target.ToString(),
            Name = DnsLabel.Show(instance.Labels[0]),
            Model = ServiceText.Model(text),
            Uuid = DeviceUuid.Parse(ServiceText.Value(text, "UUID")),
        };
}
