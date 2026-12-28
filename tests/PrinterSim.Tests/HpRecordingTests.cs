using System.Net;
using System.Text.Json;
using PrinterApp.Ipp;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>The simulated HP answers what the real one answered.</summary>
public sealed class HpRecordingTests : SimulatorTest
{
    /// <summary>Addresses, encryption and what changes with time.</summary>
    private static readonly HashSet<string> Rewritten =
    [
        "printer-uri-supported", "uri-security-supported", "uri-authentication-supported", "printer-more-info",
        "printer-icons", "printer-supply-info-uri", "printer-up-time", "printer-current-time",
    ];

    [Fact]
    public async Task Its_IPP_attributes_are_those_of_the_recording()
    {
        using var recording = JsonDocument.Parse(Fixture.Read("ipp/printer-attributes.json"));
        var recorded = recording.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => Notation.Of(p.Value));
        var answered = (await Client("hp").PrinterAsync()).ToDictionary(a => a.Name, a => Notation.Of(a.Values));

        Assert.Equal(recorded.Keys.Order(), answered.Keys.Order());
        Assert.All(recorded.Where(p => !Rewritten.Contains(p.Key)), p => Assert.Equal(p.Value, answered[p.Key]));
    }

    [Fact]
    public async Task Its_LEDM_pages_are_those_of_the_recording()
    {
        Assert.Equal(Fixture.Read("ledm/ProductUsageDyn.xml"), await Http.GetByteArrayAsync(new Uri(Simulator.Hp.Address, "DevMgmt/ProductUsageDyn.xml"), Cancel));
    }

    [Fact]
    public async Task LEDM_is_read_only()
    {
        using var content = new StringContent("<x/>");
        var response = await Http.PutAsync(new Uri(Simulator.Hp.Address, "DevMgmt/ProductStatusDyn.xml"), content, Cancel);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task No_answer_shows_the_address_of_the_recording()
    {
        var printer = await Client("hp").PrinterAsync();
        Assert.DoesNotContain(printer, a => Notation.Of(a.Values).Contains("192.0.2.", StringComparison.Ordinal));
        Assert.Contains($":{Simulator.Hp.Port}/", string.Join(' ', printer.Texts("printer-uri-supported")), StringComparison.Ordinal);
    }
}
