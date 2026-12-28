using System.Net;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;
using static PrinterApp.Devices.Tests.Tools.Sample;

namespace PrinterApp.Devices.Tests;

public sealed class PrinterRegistryTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly List<Exception> _reports = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Everything_survives_a_restart()
    {
        var added = Open().Add(Device("192.0.2.10", Uuid, "ABC123"), Who(Uuid, "ABC123", Mac));
        var registry = Open();
        registry.Rename(added.Id, " Upstairs ");
        registry.SetCapabilities(added.Id, c => c.With(new("print.color", ["true"], CapabilitySource.Ipp, CapabilityEvidence.Announced, added.SeenAt, "F1")));

        var printer = Assert.Single(Open().Printers);
        Assert.Equal((added.Id, "Upstairs", added.AddedAt), (printer.Id, printer.Name, printer.AddedAt));
        Assert.Equal(Who(Uuid, "ABC123", Mac), printer.Identity);
        Assert.Equal([IPAddress.Parse("192.0.2.10")], printer.Addresses);
        Assert.Equal((631, "ipp/print"), (Assert.Single(printer.Services).Port, printer.Services[0].Path));
        var color = printer.Capabilities["print.color"]!;
        Assert.Equal((CapabilitySource.Ipp, CapabilityEvidence.Announced, "F1"), (color.Source, color.Evidence, color.Firmware));
        Assert.Equal(["true"], color.Values);
        Assert.Empty(_reports);
    }

    [Fact]
    public void The_same_printer_at_another_address_keeps_its_place_and_its_name()
    {
        var registry = Open();
        var first = registry.Add(Device("192.0.2.10", Uuid), Who(Uuid));
        registry.Rename(first.Id, "Upstairs");
        registry.Add(Device("192.0.2.77", Uuid), Who(Uuid));

        var printer = Assert.Single(registry.Printers);
        Assert.Equal((first.Id, "Upstairs"), (printer.Id, printer.Name));
        Assert.Equal([IPAddress.Parse("192.0.2.77")], printer.Addresses);
    }

    [Fact]
    public void A_clear_service_is_forgotten_once_only_its_encrypted_form_is_left()
    {
        static DiscoveredService Service(ServiceType type, int port) => new(type, port, null, DiscoveredService.NoText);
        var registry = Open();
        registry.Add(Device("192.0.2.10", Uuid) with { Services = [Service(ServiceType.Ipp, 631), Service(ServiceType.Escl, 80)] }, Who(Uuid));
        registry.Add(Device("192.0.2.10", Uuid) with { Services = [Service(ServiceType.Ipps, 443)] }, Who(Uuid));

        Assert.Equal([ServiceType.Ipps, ServiceType.Escl], Assert.Single(registry.Printers).Services.Select(s => s.Type).OrderBy(t => t == ServiceType.Escl));
    }

    [Fact]
    public void Another_printer_at_the_same_address_is_added_next_to_it()
    {
        var registry = Open();
        registry.Add(Device("192.0.2.10", Uuid), Who(Uuid));
        registry.Add(Device("192.0.2.10", OtherUuid), Who(OtherUuid));
        Assert.Equal(2, registry.Printers.Count);
    }

    [Fact]
    public void A_printer_that_tells_nothing_is_not_added_twice_from_the_same_place()
    {
        var registry = Open();
        registry.Add(Device("192.0.2.10"), Who());
        registry.Add(Device("192.0.2.10"), Who());
        Assert.Single(registry.Printers);
        registry.Add(Device("192.0.2.11"), Who());
        registry.Add(Device("192.0.2.10", port: 8631), Who());
        Assert.Equal(3, registry.Printers.Count);
    }

    [Fact]
    public void A_removed_printer_is_gone_and_later_changes_to_it_do_nothing()
    {
        var registry = Open();
        var printer = registry.Add(Device("192.0.2.10", Uuid), Who(Uuid));
        registry.Remove(printer.Id);
        registry.Rename(printer.Id, "Ghost");
        Assert.Empty(registry.Printers);
        Assert.Empty(Open().Printers);
    }

    [Fact]
    public void Each_change_is_announced()
    {
        var counts = new List<int>();
        var registry = Open();
        registry.Changed += printers => counts.Add(printers.Count);
        registry.Remove(registry.Add(Device("192.0.2.10", Uuid), Who(Uuid)).Id);
        Assert.Equal([1, 0], counts);
    }

    [Fact]
    public void What_a_later_version_wrote_is_left_aside_without_losing_the_printer()
    {
        var registry = Open();
        var printer = registry.Add(Device("192.0.2.10", Uuid), Who(Uuid));
        var path = _folder[PrinterRegistry.FileName];
        var text = File.ReadAllText(path);
        Assert.Contains("\"Ipp\"", text);
        File.WriteAllText(path, text.Replace("\"Ipp\"", "\"Teleport\""));

        var read = Assert.Single(Open().Printers);
        Assert.Equal(printer.Id, read.Id);
        Assert.Empty(read.Services);
    }

    [Fact]
    public void A_file_locked_at_the_start_loses_no_printer()
    {
        Open().Add(Device("192.0.2.10", Uuid), Who(Uuid));
        PrinterRegistry registry;
        using (new FileStream(_folder[PrinterRegistry.FileName], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            registry = Open();
            Assert.Empty(registry.Printers);
            Assert.Throws<IOException>(() => registry.Add(Device("192.0.2.11", OtherUuid), Who(OtherUuid)));
        }
        registry.Add(Device("192.0.2.11", OtherUuid), Who(OtherUuid));
        Assert.Equal(2, Open().Printers.Count);
    }

    [Fact]
    public void Empty_places_in_the_file_are_skipped()
    {
        File.WriteAllText(_folder[PrinterRegistry.FileName], """{"version":1,"data":{"printers":[null,{"id":"11111111-2222-3333-4444-555555555555","services":[null],"capabilities":[null]}]}}""");
        Assert.Single(Open().Printers);
        Assert.Empty(_reports);
    }

    private PrinterRegistry Open() => new(new DataFolder(_folder.Root), _reports.Add);
}
