using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.Devices.Tests;

/// <summary>The whole way, with the recorded answers of a real printer.</summary>
public sealed class SimulatedPrinterTests : SimulatorTest
{
    [Fact]
    public async Task A_real_printer_tells_what_it_can_do_over_both_protocols()
    {
        var set = await ReadAsync(await AskAsync("hp"));

        var resolutions = set[CapabilityIds.ScanResolutions("glass")]!;
        Assert.Equal((CapabilitySource.Escl, CapabilityEvidence.Announced), (resolutions.Source, resolutions.Evidence));
        Assert.Contains("1200x1200", resolutions.Values);
        Assert.Equal(["50"], set[CapabilityIds.ScanFeederCapacity]!.Values);
        var formats = set[CapabilityIds.PrintFormats]!;
        Assert.Equal((CapabilitySource.Ipp, "NPM5CN2022AR"), (formats.Source, formats.Firmware));
        Assert.Contains("image/pwg-raster", formats.Values);
    }

    [Fact]
    public async Task Its_capabilities_hold_no_private_data()
    {
        var text = string.Join('\n', (await ReadAsync(await AskAsync("hp"))).All.SelectMany(c => c.Values));
        Assert.NotEmpty(text);
        foreach (var secret in new[] { "XX0000", "Test-Network", "://", "127.0.0.1", "urn:uuid" }) Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_kept_printer_is_found_again_after_a_restart_and_a_neighbour_is_not_taken_for_it()
    {
        using var folder = new TemporaryFolder();
        var finder = new PrinterFinder(address => new AddressSource(address), []);
        var hp = await AskAsync("hp");
        new PrinterRegistry(new DataFolder(folder.Root), Fail).Add(hp, await finder.IdentifyAsync(hp, Cancel));

        var kept = Assert.Single(new PrinterRegistry(new DataFolder(folder.Root), Fail).Printers);
        Assert.True(kept.Identity.IsUnique);
        Assert.Equal(FindStatus.Found, (await finder.FindAsync(kept, Cancel)).Status);

        var neighbour = await AskAsync("printer");
        var confused = kept with { Services = neighbour.Services, Addresses = neighbour.Addresses };
        Assert.Equal(FindStatus.AnotherDevice, (await finder.FindAsync(confused, Cancel)).Status);
    }

    private static void Fail(Exception exception) => Assert.Fail(exception.Message);

    private async Task<DiscoveredDevice> AskAsync(string name)
    {
        var address = Simulator.Devices.Single(d => d.Name == name).Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, ex) => Fail(ex)).RunAsync(Cancel)) found = devices;
        return Assert.Single(found);
    }

    private static async Task<CapabilitySet> ReadAsync(DiscoveredDevice device)
    {
        var set = CapabilitySet.Empty;
        foreach (var source in CapabilitySources.For(device.Addresses[0].ToString(), device.Services))
            set = set.WithReading(source.Kind, Assert.IsAssignableFrom<IReadOnlyList<Capability>>(await source.ReadAsync(Cancel)));
        return set;
    }
}
