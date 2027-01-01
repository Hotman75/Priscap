using PrinterApp.Devices.Pages;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class DevicePageFinderTests : SimulatorTest
{
    [Fact]
    public async Task The_page_the_printer_announces_is_found_with_its_port()
    {
        var address = Simulator.Devices.Single(d => d.Name == "printer").Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, _) => { }).RunAsync(Cancel)) found = devices;
        var page = await new DevicePageFinder(address.Host, Assert.Single(found).Services).FindAsync(Cancel);
        Assert.Equal($"http://127.0.0.1:{address.Port}/", page.Address?.AbsoluteUri);
    }
}
