using System.Net;

namespace PrinterApp.Discovery.Tests;

public class DeviceMergerTests
{
    private static readonly Guid A = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), B = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    [Fact]
    public void Several_services_make_one_device_whatever_the_order()
    {
        Sighting[] sightings =
        [
            Seen(ServiceType.RawPort, 9100, "192.168.1.20"),
            Seen(ServiceType.Escl, 80, "192.168.1.20", A, path: "eSCL"),
            Seen(ServiceType.Ipp, 631, "192.168.1.20", A, "Office", path: "ipp/print"),
            Seen(ServiceType.Ipp, 631, "192.168.1.20", path: null),
            Seen(ServiceType.Ipps, 631, "192.168.1.20", path: "ipp/print"),
        ];
        foreach (var order in new[] { sightings, [.. sightings.Reverse()] })
        {
            var device = Assert.Single(DeviceMerger.Merge(order));
            Assert.Equal((A, "Office"), (device.Uuid, device.Name));
            Assert.Equal([ServiceType.Ipp, ServiceType.Ipps, ServiceType.Escl, ServiceType.RawPort], device.Services.Select(s => s.Type));
            Assert.Equal("ipp/print", device.Services[0].Path);
        }
    }

    [Fact]
    public void The_same_uuid_on_two_addresses_is_one_device()
    {
        var device = Assert.Single(DeviceMerger.Merge([Seen(ServiceType.Ipp, 631, "192.168.1.20", A), Seen(ServiceType.Ipp, 631, "fe80::1", A)]));
        Assert.Equal(["192.168.1.20", "fe80::1"], device.Addresses.Select(a => a.ToString()));
    }

    [Fact]
    public void Two_uuids_on_one_address_are_two_devices()
    {
        var devices = DeviceMerger.Merge(
        [
            Seen(ServiceType.Ipp, 8631, "127.0.0.1", A, "First"),
            Seen(ServiceType.Ipp, 8632, "127.0.0.1", B, "Second"),
            Seen(ServiceType.RawPort, 9100, "127.0.0.1", null, "Second"),
        ]);
        Assert.Equal([A, B], devices.Select(d => d.Uuid));
        Assert.Equal([1, 2], devices.Select(d => d.Services.Count));
    }

    [Fact]
    public void Without_uuid_the_port_tells_two_devices_of_one_host_apart()
    {
        Assert.Equal(2, DeviceMerger.Merge([Seen(ServiceType.Ipp, 8631, "127.0.0.1"), Seen(ServiceType.Ipp, 8632, "127.0.0.1")]).Count);
        Assert.Equal(2, DeviceMerger.Merge([Seen(ServiceType.Ipp, 8631, "127.0.0.1", A), Seen(ServiceType.Ipp, 8632, "127.0.0.1")]).Count);
        Assert.Equal(2, DeviceMerger.Merge([Seen(ServiceType.Ipp, 631, "10.0.0.1", path: "queue/a"), Seen(ServiceType.Ipp, 631, "10.0.0.1", path: "queue/b")]).Count);
    }

    [Fact]
    public void A_scanner_without_uuid_on_another_usual_port_is_the_same_device()
    {
        Sighting[] sightings =
        [
            Seen(ServiceType.Escl, 8080, "192.0.2.1", Guid.NewGuid()),
            Seen(ServiceType.Escl, 80, "192.0.2.1", path: "eSCL"),
        ];
        Assert.Equal(2, Assert.Single(DeviceMerger.Merge(sightings)).Services.Count);
    }

    [Fact]
    public void The_usual_paths_of_one_port_are_one_device()
    {
        Sighting[] sightings =
        [
            Seen(ServiceType.Ipp, 631, "10.0.0.1", name: "Office", path: "ipp/printer"),
            Seen(ServiceType.Ipp, 631, "10.0.0.1", name: "Test 100", path: "ipp/print"),
        ];
        foreach (var order in new[] { sightings, [.. sightings.Reverse()] })
            Assert.Equal(["ipp/print", "ipp/printer"], Assert.Single(DeviceMerger.Merge(order)).Services.Select(s => s.Path).Order(StringComparer.Ordinal));
        Assert.Equal(2, DeviceMerger.Merge([sightings[0], Seen(ServiceType.Ipp, 8631, "10.0.0.1", path: "ipp/print")]).Count);
    }

    [Theory]
    [InlineData("printers/a", "printers/b")]
    [InlineData("ipp/print/a", "ipp/print/b")]
    [InlineData("ipp/port1", "ipp/port2")]
    [InlineData("ipp/print", "printers/a")]
    public void The_queues_of_a_print_server_stay_apart(string a, string b) =>
        Assert.Equal(2, DeviceMerger.Merge([Seen(ServiceType.Ipp, 631, "10.0.0.1", name: "Same", path: a), Seen(ServiceType.Ipp, 631, "10.0.0.1", name: "Same", path: b)]).Count);

    [Fact]
    public void What_cannot_be_attributed_stays_apart()
    {
        var devices = DeviceMerger.Merge(
            [Seen(ServiceType.Ipp, 8631, "127.0.0.1", A), Seen(ServiceType.Ipp, 8632, "127.0.0.1", B), Seen(ServiceType.RawPort, 9100, "127.0.0.1")]);
        Assert.Equal([1, 1, 1], devices.Select(d => d.Services.Count));
    }

    [Fact]
    public void Different_hosts_without_uuid_stay_apart_and_a_host_name_brings_together()
    {
        Assert.Equal(2, DeviceMerger.Merge([Seen(ServiceType.Ipp, 631, "10.0.0.1"), Seen(ServiceType.Ipp, 631, "10.0.0.2")]).Count);
        Assert.Single(DeviceMerger.Merge(
        [
            Seen(ServiceType.Ipp, 631, "10.0.0.1") with { HostName = "hp01.local" },
            Seen(ServiceType.Escl, 80, "fe80::1") with { HostName = "HP01.local" },
        ]));
    }

    [Fact]
    public void Printing_a_device_shows_nothing_private()
    {
        var sighting = Seen(ServiceType.Ipp, 631, "192.168.1.20", A, "Office of Ann") with { Model = "HP x64" };
        Assert.Equal("Ipp:631 HP x64", sighting.ToString());
        Assert.Equal("HP x64 [Ipp:631]", DeviceMerger.Merge([sighting])[0].ToString());
    }

    private static Sighting Seen(ServiceType type, int port, string address, Guid? uuid = null, string? name = null, string? path = null) =>
        new(new(type, port, path, DiscoveredService.NoText), [IPAddress.Parse(address)]) { Uuid = uuid, Name = name };
}
