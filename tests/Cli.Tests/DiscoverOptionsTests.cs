namespace PrinterApp.Cli.Tests;

public class DiscoverOptionsTests
{
    [Fact]
    public void Without_options_nothing_is_asked_directly_nor_scanned()
    {
        var options = DiscoverOptions.TryParse([])!;
        Assert.Equal((false, false, TimeSpan.FromSeconds(10)), (options.Loopback, options.Json, options.Duration));
        Assert.Null(options.Address);
        Assert.Null(options.Range);
    }

    [Fact]
    public void Options_add_up_in_any_order()
    {
        var options = DiscoverOptions.TryParse(["--scan", "192.168.1.0/24", "--json", "--address", "ipps://printer.local:8631/ipp", "--loopback", "--seconds", "3"])!;
        Assert.Equal((true, true, TimeSpan.FromSeconds(3)), (options.Loopback, options.Json, options.Duration));
        Assert.Equal(("printer.local", 8631, "ipp", true), (options.Address?.Host, options.Address?.Port, options.Address?.Path, options.Address?.IsSecure));
        Assert.Equal(254, options.Range?.Count);
    }

    [Fact]
    public void An_address_may_have_a_zone() =>
        Assert.Equal("[fe80::1%12]", DiscoverOptions.TryParse(["--address", "fe80::1%12"])?.Address?.Host);

    [Theory]
    [InlineData("--address")]
    [InlineData("--address", "http://printer.local/")]
    [InlineData("--address", "two words")]
    [InlineData("--address", "192.168.010.1")]
    [InlineData("--address", "10")]
    [InlineData("--address", "--json")]
    [InlineData("--scan")]
    [InlineData("--scan", "8.8.8.0/24")]
    [InlineData("--scan", "10.0.0.0/8")]
    [InlineData("--scan", "192.168.010.1")]
    [InlineData("--scan", "--json")]
    [InlineData("--seconds")]
    [InlineData("--seconds", "0")]
    [InlineData("--seconds", "601")]
    [InlineData("--seconds", "-1")]
    [InlineData("--unknown")]
    [InlineData("192.168.1.20")]
    public void Refuses_what_it_does_not_understand(params string[] args) => Assert.Null(DiscoverOptions.TryParse(args));
}
