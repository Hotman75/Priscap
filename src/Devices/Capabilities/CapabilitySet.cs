namespace PrinterApp.Devices.Capabilities;

/// <summary>Everything known about what a device can do. Sources may disagree: all they say is kept.</summary>
public sealed class CapabilitySet(IEnumerable<Capability> all)
{
    public static CapabilitySet Empty { get; } = new([]);

    public IReadOnlyList<Capability> All { get; } = [.. all];

    /// <summary>The best proof for each capability; the latest one between equals.</summary>
    public IEnumerable<Capability> Effective => All.GroupBy(c => c.Id).Select(Best);

    public Capability? this[string id] => All.Where(c => c.Id == id).ToList() is { Count: > 0 } claims ? Best(claims) : null;

    /// <summary>Takes a new reading of one source. What it announced before is forgotten, what was tried is not.</summary>
    public CapabilitySet WithReading(CapabilitySource source, IEnumerable<Capability> reading) =>
        new([.. All.Where(c => c.Source != source || c.Evidence != CapabilityEvidence.Announced), .. reading]);

    /// <summary>Adds the result of a trial, in place of the previous one for the same capability.</summary>
    public CapabilitySet With(Capability trial) =>
        new([.. All.Where(c => (c.Id, c.Source, c.Strength) != (trial.Id, trial.Source, trial.Strength)), trial]);

    private static Capability Best(IEnumerable<Capability> claims) => claims.OrderByDescending(c => c.Strength).ThenByDescending(c => c.SeenAt).First();
}
