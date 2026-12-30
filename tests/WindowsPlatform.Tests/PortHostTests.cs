using PrinterApp.WindowsPlatform.Printing;

namespace PrinterApp.WindowsPlatform.Tests;

public class PortHostTests
{
    [Theory]
    [InlineData("IP_10.0.0.5", "10.0.0.5", null, "10.0.0.5")]
    [InlineData("IP_10.0.0.5", "10.0.0.5", "10.0.0.5", "10.0.0.5")]
    [InlineData("Office", "printer.local", "10.0.0.5", "printer.local", "10.0.0.5")]
    [InlineData("Office", " ", "10.0.0.5", "10.0.0.5")]
    [InlineData("http://10.0.0.5:8631/printers/Office", null, null, "ipp://10.0.0.5:8631/printers/Office", "10.0.0.5")]
    [InlineData("http://10.0.0.5/ipp", null, null, "ipp://10.0.0.5:80/ipp", "10.0.0.5")]
    [InlineData("ipps://printer.local/ipp/print", null, null, "ipps://printer.local/ipp/print", "printer.local")]
    [InlineData("USB001", null, null)]
    [InlineData("PORTPROMPT:", null, null)]
    [InlineData("WSD-0a1b2c3d", null, null)]
    [InlineData(@"\\server\printer", null, null)]
    [InlineData(@"C:\out.pdf", null, null)]
    public void Finds_the_device_behind_a_port(string port, string? hostName, string? address, params string[] expected) =>
        Assert.Equal(expected, PortHost.Of(port, hostName, address));

    [Theory]
    [InlineData("IP_10.0.0.5", "10.0.0.5", null, "10.0.0.5")]
    [InlineData("Office", "printer.local", "10.0.0.5", "printer.local")]
    [InlineData("Office", " ", "10.0.0.5", "10.0.0.5")]
    [InlineData("Office", "fe80::1", null, "fe80::1")]
    [InlineData("http://10.0.0.5:8631/printers/Office", null, null, "10.0.0.5")]
    [InlineData("USB001", null, null, null)]
    public void Tells_where_a_port_sends_its_documents_now(string port, string? hostName, string? address, string? expected) =>
        Assert.Equal(expected, PortHost.TargetOf(port, hostName, address));

    [Fact]
    public void Reads_the_printers_of_this_computer()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        if (OperatingSystem.IsWindows()) Assert.All(InstalledPrinterHosts.Read(), host => Assert.False(string.IsNullOrWhiteSpace(host)));
    }
}
