using System.Net;
using System.Net.NetworkInformation;
using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Tests.Tools;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using static PrinterApp.Devices.Tests.Tools.Sample;

namespace PrinterApp.Devices.Tests;

public class PrinterFinderTests
{
    private const string Last = "192.0.2.10";
    private const string Elsewhere = "192.0.2.77";

    private readonly Dictionary<string, FakeSource> _hosts = [];
    private readonly List<string> _asked = [];

    [Fact]
    public async Task It_is_found_at_its_last_address()
    {
        _hosts[Last] = new(Device(Last, Uuid));
        Assert.Equal(FindStatus.Found, (await FindAsync(Who(Uuid))).Status);
    }

    [Fact]
    public async Task It_is_found_at_another_address_when_it_announces_itself()
    {
        _hosts[Elsewhere] = new(Device(Elsewhere, Uuid));
        var result = await FindAsync(Who(Uuid), Device(Elsewhere, Uuid));
        Assert.Equal(FindStatus.Found, result.Status);
        Assert.Equal([IPAddress.Parse(Elsewhere)], result.Device!.Addresses);
    }

    [Fact]
    public async Task Another_printer_that_took_its_address_is_never_taken_for_it()
    {
        _hosts[Last] = new(Device(Last, OtherUuid));
        Assert.Equal(FindStatus.AnotherDevice, (await FindAsync(Who(Uuid))).Status);

        _hosts[Elsewhere] = new(Device(Elsewhere, Uuid));
        var moved = await FindAsync(Who(Uuid), Device(Last, OtherUuid), Device(Elsewhere, Uuid));
        Assert.Equal((FindStatus.Found, IPAddress.Parse(Elsewhere)), (moved.Status, moved.Device!.Addresses[0]));
    }

    [Fact]
    public async Task Without_proof_the_same_model_is_only_a_candidate_and_another_model_is_refused()
    {
        _hosts[Last] = new(Device(Last));
        Assert.Equal(FindStatus.Unconfirmed, (await FindAsync(Who(Uuid))).Status);
        _hosts[Last] = new(Device(Last, model: "Other"));
        Assert.Equal(FindStatus.AnotherDevice, (await FindAsync(Who(Uuid))).Status);
    }

    [Fact]
    public async Task The_mac_address_is_enough_when_nothing_else_is_known()
    {
        _hosts[Last] = new(Device(Last));
        Assert.Equal(FindStatus.Found, (await FindAsync(Who(mac: Mac), macs: new FakeMacs(Mac))).Status);
    }

    [Fact]
    public async Task An_announced_device_of_the_same_model_is_asked_who_it_is()
    {
        _hosts[Elsewhere] = new(Device(Elsewhere, serial: "ABC123"));
        var result = await FindAsync(Who(serial: "ABC123"), Device(Elsewhere));
        Assert.Equal(FindStatus.Found, result.Status);
        Assert.Equal([Last, Elsewhere], _asked);
    }

    [Fact]
    public async Task An_announced_device_of_another_model_is_left_alone()
    {
        Assert.Equal(FindStatus.NotFound, (await FindAsync(Who(serial: "ABC123"), Device(Elsewhere, model: "Other"))).Status);
        Assert.Equal([Last], _asked);
    }

    [Fact]
    public async Task An_announcement_is_not_believed_when_the_device_says_otherwise()
    {
        _hosts[Elsewhere] = new(Device(Elsewhere, Uuid, "OTHER1"));
        Assert.Equal(FindStatus.NotFound, (await FindAsync(Who(Uuid, "ABC123"), Device(Elsewhere, Uuid))).Status);
    }

    [Fact]
    public async Task A_refused_certificate_at_a_new_address_is_told_too()
    {
        _hosts[Elsewhere] = new() { Failure = new DiscoveryException(DiscoveryError.CertificateRefused) };
        Assert.Equal(FindStatus.CertificateRefused, (await FindAsync(Who(Uuid), Device(Elsewhere, Uuid))).Status);
    }

    [Fact]
    public async Task A_scanner_with_another_model_name_may_still_be_this_printer()
    {
        _hosts[Last] = new(Device(Last, model: "psc") with { Services = [new(ServiceType.Escl, 80, "eSCL", DiscoveredService.NoText)] });
        Assert.Equal(FindStatus.Unconfirmed, (await FindAsync(Who(Uuid))).Status);
    }

    [Fact]
    public void A_result_shows_no_address()
    {
        var result = new FindResult(FindStatus.Found, Device(Last, Uuid, "ABC123"), Who(Uuid, "ABC123", Mac)) { Certificate = new(Last, "f00d", DateTimeOffset.UnixEpoch) };
        foreach (var secret in new[] { Last, "ABC123", "1111", Mac.ToString() }) Assert.DoesNotContain(secret, result.ToString());
    }

    [Fact]
    public async Task A_refused_certificate_is_told()
    {
        _hosts[Last] = new() { Failure = new DiscoveryException(DiscoveryError.CertificateRefused) };
        Assert.Equal(FindStatus.CertificateRefused, (await FindAsync(Who(Uuid))).Status);
    }

    [Fact]
    public async Task A_printer_that_only_kept_its_encrypted_service_is_still_found()
    {
        _hosts[Last + ":443"] = new(Device(Last, Uuid, port: 443));
        Assert.Equal(FindStatus.Found, (await FindAsync(WithBoth(Who(Uuid)))).Status);
    }

    [Fact]
    public async Task A_certificate_does_not_matter_when_the_clear_service_answers()
    {
        _hosts[Last] = new(Device(Last));
        _hosts[Last + ":443"] = new() { Failure = new DiscoveryException(DiscoveryError.CertificateRefused) };
        Assert.Equal(FindStatus.Unconfirmed, (await FindAsync(WithBoth(Who(Uuid)))).Status);
        _hosts.Remove(Last);
        Assert.Equal(FindStatus.CertificateRefused, (await FindAsync(WithBoth(Who(Uuid)))).Status);
    }

    [Fact]
    public async Task A_refused_certificate_never_hides_that_another_device_took_the_address()
    {
        var wanted = Kept(Who(Uuid)) with
        {
            Services = [new(ServiceType.Ipp, 631, "ipp/print", DiscoveredService.NoText), new(ServiceType.EsclSecure, 443, "eSCL", DiscoveredService.NoText)],
        };
        _hosts[Last] = new(Device(Last, OtherUuid));
        _hosts[Last + ":443"] = new() { Failure = new DiscoveryException(DiscoveryError.CertificateRefused) };
        Assert.Equal(FindStatus.AnotherDevice, (await FindAsync(wanted)).Status);
    }

    [Fact]
    public async Task It_is_said_whether_a_certificate_was_refused_where_the_printer_is_expected()
    {
        var refusal = new FakeSource { Failure = new DiscoveryException(DiscoveryError.CertificateRefused) };
        _hosts[Last] = refusal;
        Assert.True((await FindAsync(Who(Uuid))).IsAtFirstHost);
        _hosts[Last] = new(Device(Last, OtherUuid));
        _hosts[Elsewhere] = refusal;
        var elsewhere = await FindAsync(Who(Uuid), Device(Elsewhere, Uuid));
        Assert.Equal((FindStatus.CertificateRefused, false), (elsewhere.Status, elsewhere.IsAtFirstHost));
        _hosts[Last] = new(Device(Last));
        Assert.Equal(FindStatus.Unconfirmed, (await FindAsync(Who(Uuid), Device(Elsewhere, Uuid))).Status);
    }

    private static RegisteredPrinter WithBoth(DeviceIdentity wanted) => Kept(wanted) with
    {
        Services = [new(ServiceType.Ipp, 631, "ipp/print", DiscoveredService.NoText), new(ServiceType.Ipps, 443, "ipp/print", DiscoveredService.NoText)],
    };

    private static RegisteredPrinter Kept(DeviceIdentity wanted) => new(Guid.NewGuid(), "Office", wanted, DateTimeOffset.UnixEpoch)
    {
        Addresses = [IPAddress.Parse(Last)],
        Services = [new(ServiceType.Ipp, 631, "ipp/print", DiscoveredService.NoText)],
    };

    private Task<FindResult> FindAsync(RegisteredPrinter printer) => new PrinterFinder(Ask, []).FindAsync(printer, TestContext.Current.CancellationToken);

    private Task<FindResult> FindAsync(DeviceIdentity wanted, params DiscoveredDevice[] announced) => FindAsync(wanted, null, announced);

    private Task<FindResult> FindAsync(DeviceIdentity wanted, IMacAddressReader? macs, params DiscoveredDevice[] announced) =>
        new PrinterFinder(Ask, [new FakeSource(announced)], macs).FindAsync(Kept(wanted), TestContext.Current.CancellationToken);

    private FakeSource Ask(DeviceAddress address)
    {
        _asked.Add(address.Host);
        return _hosts.GetValueOrDefault(address.IsSecure is true ? $"{address.Host}:{address.Port}" : address.Host) ?? new();
    }

    private sealed class FakeMacs(PhysicalAddress mac) : IMacAddressReader
    {
        public Task<PhysicalAddress?> ReadAsync(IPAddress address, CancellationToken cancellationToken) => Task.FromResult<PhysicalAddress?>(mac);
    }
}
