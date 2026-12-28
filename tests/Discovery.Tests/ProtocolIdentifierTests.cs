using System.Net;
using PrinterApp.Discovery.Probing;
using PrinterApp.Discovery.Scan;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Tests;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Discovery.Tests;

public class ProtocolIdentifierTests
{
    [Fact]
    public async Task Each_path_that_is_tried_waits_for_its_turn()
    {
        using var web = new FakePrinter(_ => FakePrinter.Http("404 Not Found", []));
        var turns = 0;
        var result = await new IppProbe(new()).ReadAsync(
            "127.0.0.1", web.Port, isSecure: false, path: null, TestContext.Current.CancellationToken, () => { turns++; return Task.CompletedTask; });
        Assert.Null(result.Service);
        Assert.Equal((3, 3), (turns, web.Requests.Count));
    }

    [Fact]
    public async Task Tls_is_tried_on_the_ipp_port_when_plain_ipp_fails()
    {
        using var certificate = TestCertificate.SelfSigned();
        using var printer = new FakePrinter(
            FakePrinter.Ipp(IppStatus.Ok, new IppGroup(IppTag.PrinterAttributes, new IppAttributes().Add("printer-info", IppValue.Text(IppTag.Text, "Office")))), certificate);
        var turns = 0;
        var identifier = new ProtocolIdentifier(new() { AcceptCertificate = _ => true });
        var result = await identifier.ReadIppAsync("127.0.0.1", printer.Port, () => { turns++; return Task.CompletedTask; }, TestContext.Current.CancellationToken);
        Assert.Equal((ServiceType.Ipps, "Office"), (result.Service?.Type, result.Name));
        Assert.InRange(turns, 2, 4);
    }

    [Fact]
    public async Task Nothing_is_sent_to_the_raw_port()
    {
        var sighting = await new ProtocolIdentifier().IdentifyAsync(
            new(IPAddress.Loopback, ScanPorts.Raw), () => throw new InvalidOperationException("No connection is needed."), TestContext.Current.CancellationToken);
        Assert.Equal(ServiceType.RawPort, sighting?.Service.Type);
    }

    [Fact]
    public async Task Any_other_port_is_refused() =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            new ProtocolIdentifier().IdentifyAsync(new(IPAddress.Loopback, 22), () => Task.CompletedTask, TestContext.Current.CancellationToken));
}
