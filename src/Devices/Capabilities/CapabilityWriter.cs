namespace PrinterApp.Devices.Capabilities;

/// <summary>Collects what one source announces in one answer. Ignores what is empty and shortens what is absurdly long.</summary>
internal sealed class CapabilityWriter(CapabilitySource source, DateTimeOffset seenAt, string? firmware)
{
    private const int MaximumValues = 1000, MaximumLength = 255;

    private readonly List<Capability> _capabilities = [];

    public IReadOnlyList<Capability> Capabilities => _capabilities;

    public void Add(string id, IEnumerable<string?> values)
    {
        var kept = values.OfType<string>().Where(v => v.Length is > 0 and <= MaximumLength).Distinct().Take(MaximumValues).ToList();
        if (kept.Count > 0) _capabilities.Add(new(id, kept, source, CapabilityEvidence.Announced, seenAt, firmware));
    }
}
