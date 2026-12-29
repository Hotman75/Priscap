using System.Text;
using PrinterApp.Devices.Hp;
using PrinterApp.Discovery;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class HpAlertsTests : SimulatorTest
{
    /// <summary>The simulator gives the recordings of a real printer.</summary>
    [Theory]
    [InlineData("normal", "inPowerSave")]
    [InlineData("ink-low", "cartridgeVeryLow")]
    [InlineData("feeder-misfeed", "scannerAdfMispick")]
    public async Task Reads_what_the_printer_shows(string scenario, string expected)
    {
        await Simulator.Hp.ChangeAsync(Scenario.Find(scenario)!);

        var alerts = await ReadAsync("HP Officejet 5740 series");

        Assert.Contains(expected, alerts);
        Assert.Contains("genuineHP", alerts);
        Assert.Equal(alerts.Distinct(), alerts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>")]
    [InlineData("<a><StatusCategory> </StatusCategory></a>")]
    [InlineData("<!DOCTYPE a [<!ENTITY e 'jam'>]><a><StatusCategory>&e;</StatusCategory></a>")]
    public void What_is_not_the_page_says_nothing(string page) => Assert.Empty(HpAlertsPage.Read(Encoding.UTF8.GetBytes(page)));

    /// <summary>An alert in the list may stop nothing.</summary>
    [Fact]
    public void The_state_is_told_apart_from_the_alerts()
    {
        var page = Encoding.UTF8.GetBytes("<a><StatusCategory>ready</StatusCategory><ProductStatusAlertID>cartridgeVeryLow</ProductStatusAlertID></a>");

        Assert.Equal(["ready"], HpAlertsPage.ReadState(page));
    }

    [Fact]
    public void Does_not_keep_more_than_a_printer_can_say() => Assert.Equal(64, HpAlertsPage.Read(Encoding.UTF8.GetBytes(
        $"<a>{string.Concat(Enumerable.Range(0, 500).Select(i => $"<ProductStatusAlertID>{i}</ProductStatusAlertID>"))}</a>")).Count);

    [Fact]
    public async Task Asks_only_hp_printers() => Assert.Empty(await ReadAsync("Another printer"));

    private Task<IReadOnlyList<string>> ReadAsync(string model)
    {
        var address = Simulator.Hp.Address;
        return new HpAlertsReader(address.Host, model, [new(ServiceType.Escl, address.Port, null, DiscoveredService.NoText)]).ReadAsync(Cancel);
    }
}
