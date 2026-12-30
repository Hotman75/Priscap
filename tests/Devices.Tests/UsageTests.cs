using System.Text;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Usage;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class UsageTests : SimulatorTest
{
    [Fact]
    public async Task An_hp_printer_tells_its_pages()
    {
        var address = Simulator.Devices.Single(d => d.Name == "hp").Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, _) => { }).RunAsync(Cancel)) found = devices;
        var reader = new PrinterUsageReader(address.Host, "HP Officejet 5740 series", Assert.Single(found).Services);
        var usage = await reader.ReadAsync(Cancel);
        Assert.Equal(new PageCount(100, PageCounter.Hp), usage.Pages);
        // The sample was made anonymous: each of its counters says 100.
        Assert.Collection(usage.Drops,
            color => Assert.Equal((700, 100, 100, 100), (color.Total, color.Upkeep, color.LowInk, color.Cartridges)),
            black => Assert.Equal(["#000000"], black.Colors));
        Assert.InRange((await reader.ReadUpTimeAsync(Cancel))!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void The_share_of_the_cleanings_is_computed_for_each_cartridge()
    {
        var usage = Read(Cartridge("CyanMagentaYellow", ("HPDropsCount", 40), ("HPDropsCount", 20), ("LDWDropsCount", 30), ("nonHPDropsCount", 10), ("OOISensorFiredDropsCount", 1000), ("serviceDropsCount", 34))
            + Cartridge("Black", ("HPDropsCount", 100), ("serviceDropsCount", 102)));
        Assert.Equal(12, usage.Pages?.Number);
        Assert.Collection(usage.Upkeep,
            color => { Assert.Equal(["#00FFFF", "#FF00FF", "#FFFF00"], color.Colors); Assert.Equal(34, color.Percent); },
            black => { Assert.Equal(["#000000"], black.Colors); Assert.Equal(100, black.Percent); });
        Assert.Collection(usage.Drops,
            color => Assert.Equal((100, 34, 1000, null), (color.Total, color.Upkeep, color.LowInk, color.Cartridges)),
            black => Assert.Equal((100, 102, null, null), (black.Total, black.Upkeep, black.LowInk, black.Cartridges)));
    }

    [Fact]
    public void Counters_that_count_nothing_say_nothing() =>
        Assert.Empty(Read(Cartridge("Black", ("HPDropsCount", 50), ("serviceDropsCount", 0)) + Cartridge("Black", ("serviceDropsCount", 9)) + Cartridge("Black")).Upkeep);

    [Fact]
    public void Counters_that_mean_something_else_are_not_believed() =>
        Assert.Empty(Read(Cartridge("Black", ("HPDropsCount", 50), ("serviceDropsCount", 60))).Upkeep);

    [Fact]
    public async Task A_silent_printer_is_not_one_that_does_not_tell()
    {
        // A name that never exists: on some machines, a web server answers at every local address.
        var usage = await new PrinterUsageReader("nobody.invalid", "HP Officejet 5740 series", []).ReadAsync(Cancel);
        Assert.Equal((false, null), (usage.HasAnswered, usage.Pages));
    }

    [Fact]
    public void A_color_that_is_not_known_is_not_guessed() =>
        Assert.Empty(Assert.Single(Read(Cartridge("LightCyan", ("HPDropsCount", 1), ("serviceDropsCount", 1))).Upkeep).Colors);

    [Theory]
    [InlineData("")]
    [InlineData("<html>Not found")]
    [InlineData("<!DOCTYPE a [<!ENTITY b \"c\">]><a>&b;</a>")]
    public void What_is_not_the_page_says_nothing(string page) => Assert.Same(PrinterUsage.Unknown, HpUsagePage.Read(Encoding.UTF8.GetBytes(page)));

    [Theory]
    [InlineData("HP Officejet 5740 series", true)]
    [InlineData("Hewlett-Packard HP LaserJet", true)]
    [InlineData("Brother HL-L2350DW", false)]
    [InlineData(null, false)]
    public void Only_hp_printers_are_asked_for_their_own_page(string? model, bool isAsked) => Assert.Equal(isAsked, HpPageReader.IsHp(model));

    private static PrinterUsage Read(string cartridges) => HpUsagePage.Read(Encoding.UTF8.GetBytes(
        $"<u:Usage xmlns:u=\"u\" xmlns:d=\"d\"><u:PrinterSubunit><d:TotalImpressions PEID=\"1\"> 12 </d:TotalImpressions></u:PrinterSubunit><u:ConsumableSubunit>{cartridges}</u:ConsumableSubunit></u:Usage>"));

    private static string Cartridge(string color, params (string Type, int Count)[] drops) =>
        $"<u:Consumable><d:MarkerColor>{color}</d:MarkerColor>{string.Concat(drops.Select(d => $"<d:Use><d:MarkingAgentCount>{d.Count}</d:MarkingAgentCount><d:MarkingAgentCountType>{d.Type}</d:MarkingAgentCountType></d:Use>"))}</u:Consumable>";
}
