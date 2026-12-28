using PrinterApp.Devices.Capabilities;

namespace PrinterApp.Devices.Tests;

public class CapabilitySetTests
{
    private static readonly DateTimeOffset Monday = new(2026, 1, 5, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void What_was_measured_wins_over_what_is_announced_even_later()
    {
        var set = CapabilitySet.Empty.With(Claim("1200", CapabilitySource.Measurement, CapabilityEvidence.Measured, 0)).WithReading(CapabilitySource.Escl, [Claim("4800", CapabilitySource.Escl, CapabilityEvidence.Announced, 5)]);
        Assert.Equal(["1200"], set["x"]!.Values);
        Assert.Equal(2, set.All.Count);
    }

    [Fact]
    public void A_new_reading_replaces_the_previous_one_of_the_same_source_only()
    {
        var set = CapabilitySet.Empty
            .WithReading(CapabilitySource.Ipp, [Claim("a", CapabilitySource.Ipp, CapabilityEvidence.Announced, 0)])
            .WithReading(CapabilitySource.Escl, [Claim("b", CapabilitySource.Escl, CapabilityEvidence.Announced, 0)])
            .WithReading(CapabilitySource.Ipp, []);
        Assert.Equal(["b"], Assert.Single(set.All).Values);
    }

    [Fact]
    public void Between_equal_proofs_the_latest_wins()
    {
        var set = new CapabilitySet([Claim("new", CapabilitySource.Escl, CapabilityEvidence.Announced, 3), Claim("old", CapabilitySource.Ipp, CapabilityEvidence.Announced, 0)]);
        Assert.Equal(["new"], Assert.Single(set.Effective).Values);
    }

    private static Capability Claim(string value, CapabilitySource source, CapabilityEvidence evidence, int day) => new("x", [value], source, evidence, Monday.AddDays(day), null);
}
