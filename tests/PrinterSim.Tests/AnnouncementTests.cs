using System.Text;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Tests;

public sealed class AnnouncementTests : SimulatorTest
{
    [Fact]
    public void Each_device_offers_its_services()
    {
        Assert.Equal(["_ipp._tcp"], Simulator.Printer.Services.Select(s => s.Type));
        Assert.Equal(["_ipp._tcp", "_uscan._tcp"], Simulator.Hp.Services.Select(s => s.Type));
        Assert.Equal(["_uscan._tcp"], Simulator.Scanner.Services.Select(s => s.Type));
        Assert.All(Simulator.Devices, d => Assert.All(d.Services, s => Assert.Equal(d.Port, s.Port)));
    }

    [Fact]
    public void The_texts_describe_the_device()
    {
        var (printer, scanner) = (Simulator.Hp.Services[0], Simulator.Hp.Services[1]);
        Assert.Contains("_universal", printer.Subtypes);
        Assert.Equal(("1", "ipp/print", "T", "T"), (printer.Text["txtvers"], printer.Text["rp"], printer.Text["Color"], printer.Text["Duplex"]));
        Assert.Contains("image/pwg-raster", printer.Text["pdl"], StringComparison.Ordinal);
        Assert.Contains("OfficeJet 5740", printer.Text["ty"], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(36, printer.Text["UUID"].Length);
        Assert.Equal(printer.Instance, scanner.Instance);
        Assert.Equal(("eSCL", "2.5"), (scanner.Text["rs"], scanner.Text["vers"]));
        Assert.Contains("color", scanner.Text["cs"], StringComparison.Ordinal);
        Assert.Equal("platen,adf", Simulator.Scanner.Services[0].Text["is"]);
    }

    [Fact]
    public void Everything_fits_in_the_limits_of_DNS() =>
        Assert.All(Simulator.Devices.SelectMany(d => d.Services), service =>
        {
            Assert.InRange(Encoding.UTF8.GetByteCount(service.Instance), 1, 63);
            Assert.All(service.Text, t => Assert.InRange(Encoding.UTF8.GetByteCount($"{t.Key}={t.Value}"), 1, 255));
        });

    [Fact]
    public async Task An_offline_device_offers_nothing_and_says_so()
    {
        var changes = 0;
        Simulator.Hp.Changed += (_, _) => changes++;
        await Simulator.Hp.ChangeAsync(Scenario.Offline);
        Assert.Empty(Simulator.Hp.Services);
        await Simulator.Hp.ChangeAsync(Scenario.Normal);
        Assert.Equal((2, 2), (Simulator.Hp.Services.Count, changes));
    }
}
