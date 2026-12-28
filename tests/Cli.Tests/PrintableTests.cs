using System.Net;
using System.Text.Json;
using PrinterApp.Discovery;

namespace PrinterApp.Cli.Tests;

public class PrintableTests
{
    private const string Hostile = "a\u001b[2J\r\n\u009b\u007f\u202e\u200b\u2028b";

    [Fact]
    public void Nothing_a_device_says_acts_on_the_terminal()
    {
        Assert.Equal("a\uFFFD[2J\uFFFD\uFFFD\uFFFD\uFFFD\uFFFD\uFFFD\uFFFDb", Printable.Line(Hostile));
        Assert.Equal("Bureau \u00E9 \U0001F5A8", Printable.Line("Bureau \u00E9 \U0001F5A8"));
        var service = new DiscoveredService(ServiceType.Ipp, 631, Hostile, DiscoveredService.NoText);
        var device = new DiscoveredDevice(Hostile, Hostile, null, Hostile, [IPAddress.Loopback], [service]);
        Assert.All(DiscoverCommand.Lines(device).Select(Printable.Line), l => Assert.DoesNotContain(l, c => char.IsControl(c) || c is '\u202e' or '\u200b' or '\u2028'));
    }

    [Fact]
    public void Json_is_harmless_too_and_loses_nothing()
    {
        var json = DiscoverCommand.ToJson([new(Hostile, null, null, null, [], [])]);
        Assert.DoesNotContain(json.Replace(Environment.NewLine, "", StringComparison.Ordinal), c => char.IsControl(c) || c is '\u202e' or '\u200b' or '\u2028');
        Assert.Equal(Hostile, JsonDocument.Parse(json).RootElement[0].GetProperty("name").GetString());
    }
}
