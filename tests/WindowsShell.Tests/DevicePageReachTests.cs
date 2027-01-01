using PrinterApp.WindowsShell.DevicePages;

namespace PrinterApp.WindowsShell.Tests;

/// <summary>The page of a printer reaches the printer, and nothing else.</summary>
public sealed class DevicePageReachTests
{
    private readonly DevicePageReach _reach = new(["192.0.2.7", "[fe80::7]", "Printer.local"]);

    [Theory]
    [InlineData("http://192.0.2.7/")]
    [InlineData("https://192.0.2.7:8443/sleep?on=1")]
    [InlineData("http://[fe80::7]/")]
    [InlineData("http://PRINTER.local/a")]
    public void The_printer_is_reached_under_each_of_its_names(string address)
    {
        Assert.True(_reach.CanShow(address));
        Assert.True(_reach.CanFrame(address));
        Assert.True(_reach.CanLoad(address));
    }

    [Theory]
    [InlineData("http://192.0.2.8/")]
    [InlineData("https://maker.example/")]
    [InlineData("http://192.0.2.7.maker.example/")]
    [InlineData("http://192.0.2.7@maker.example/")]
    [InlineData("http://localhost/")]
    [InlineData("ws://maker.example/")]
    [InlineData("ftp://192.0.2.7/")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ms-settings:printers")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    public void Nothing_else_is(string address)
    {
        Assert.False(_reach.CanShow(address));
        Assert.False(_reach.CanFrame(address));
        Assert.False(_reach.CanLoad(address));
    }

    [Theory]
    [InlineData("data:text/html,hello")]
    [InlineData("about:blank")]
    [InlineData("blob:http://192.0.2.7/1")]
    public void What_a_page_makes_itself_stays_within_it(string address)
    {
        Assert.False(_reach.CanShow(address));
        Assert.True(_reach.CanFrame(address));
        Assert.True(_reach.CanLoad(address));
    }

    [Fact]
    public void A_socket_to_the_printer_is_part_of_its_page()
    {
        Assert.True(_reach.CanLoad("ws://192.0.2.7/events"));
        Assert.False(_reach.CanShow("ws://192.0.2.7/events"));
    }

    [Fact]
    public void The_browser_knows_no_other_name()
    {
        var arguments = _reach.BrowserArguments;

        Assert.Contains("\"MAP Printer.local 192.0.2.7, MAP * ~NOTFOUND, EXCLUDE 192.0.2.7", arguments, StringComparison.Ordinal);
        Assert.Contains("EXCLUDE [fe80::7], EXCLUDE fe80::7", arguments, StringComparison.Ordinal);
    }

    [Fact]
    public void A_printer_known_by_its_name_only_is_reached_by_it()
    {
        var reach = new DevicePageReach(["Printer.local"]);

        Assert.Contains("\"EXCLUDE Printer.local, MAP * ~NOTFOUND\"", reach.BrowserArguments, StringComparison.Ordinal);
    }

    [Fact]
    public void Calls_between_browsers_go_nowhere_by_themselves()
    {
        Assert.Contains("--webrtc-ip-handling-policy=disable_non_proxied_udp", _reach.BrowserArguments, StringComparison.Ordinal);
        Assert.Contains("--force-webrtc-ip-handling-policy=disable_non_proxied_udp", _reach.BrowserArguments, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("a.LocalHost")]
    [InlineData("1.2")]
    [InlineData("a.0x7f")]
    [InlineData("a\" --disable-web-security")]
    [InlineData("a, EXCLUDE *")]
    [InlineData("*")]
    public void A_name_from_the_network_adds_nothing_to_the_command_line(string host)
    {
        var reach = new DevicePageReach([host, "192.0.2.7"]);

        Assert.Equal(new DevicePageReach(["192.0.2.7"]).BrowserArguments, reach.BrowserArguments);
    }
}
