using System.Security.Cryptography;
using System.Text;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Tests;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Discovery.Tests;

public class AddressSourceTests
{
    private const string Uuid = "5740aaaa-0000-0000-0000-000000000001";

    private static readonly byte[] Scanner = Encoding.UTF8.GetBytes($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <scan:ScannerCapabilities xmlns:scan="http://schemas.hp.com/imaging/escl/2011/05/03" xmlns:pwg="http://www.pwg.org/schemas/2010/12/sm">
          <pwg:Version>2.0</pwg:Version><pwg:MakeAndModel>Test 100</pwg:MakeAndModel><scan:UUID>{Uuid}</scan:UUID>
        </scan:ScannerCapabilities>
        """);

    [Fact]
    public async Task Reads_the_printer_then_the_scanner_and_finds_one_device()
    {
        using var printer = new FakePrinter(Answer);
        var devices = await FindAsync($"127.0.0.1:{printer.Port}");
        var device = Assert.Single(devices);
        Assert.Equal(("Office", "Test 100", Guid.Parse(Uuid)), (device.Name, device.Model, device.Uuid));
        Assert.Equal([ServiceType.Ipp, ServiceType.Escl], device.Services.Select(s => s.Type));
        Assert.Equal(["ipp/print", "eSCL"], device.Services.Select(s => s.Path));
        Assert.All(printer.Requests.Where(IsIpp), r => Assert.Equal((ushort)IppOperation.GetPrinterAttributes, r.Message.Code));
        Assert.All(printer.Requests.Where(r => !IsIpp(r)), r => Assert.StartsWith("GET /eSCL/ScannerCapabilities ", r.Head, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Tries_the_other_usual_paths_but_only_the_one_that_was_typed()
    {
        using var printer = new FakePrinter(r => r.Head.StartsWith("POST /ipp ", StringComparison.Ordinal) ? Answer(r) : FakePrinter.Http("404 Not Found", []));
        Assert.Equal("ipp", Assert.Single(await FindAsync($"ipp://127.0.0.1:{printer.Port}")).Services[0].Path);
        var error = await Assert.ThrowsAsync<DiscoveryException>(() => FindAsync($"ipp://127.0.0.1:{printer.Port}/other"));
        Assert.Equal(DiscoveryError.NotAPrinter, error.Error);
    }

    [Fact]
    public async Task Says_why_nothing_was_found()
    {
        int port;
        using (var printer = new FakePrinter(_ => FakePrinter.Ok("<html/>"u8.ToArray())))
        {
            port = printer.Port;
            var other = await Assert.ThrowsAsync<DiscoveryException>(() => FindAsync($"127.0.0.1:{port}"));
            Assert.Equal(DiscoveryError.NotAPrinter, other.Error);
        }
        var error = await Assert.ThrowsAsync<DiscoveryException>(() => FindAsync($"127.0.0.1:{port}"));
        Assert.Equal(DiscoveryError.NoAnswer, error.Error);
    }

    [Fact]
    public async Task Says_that_a_certificate_was_refused_even_when_the_scanner_answers()
    {
        using var certificate = TestCertificate.SelfSigned();
        using var printer = new FakePrinter(r => IsIpp(r) ? FakePrinter.Http("404 Not Found", []) : FakePrinter.Ok(Scanner), certificate, isAlsoPlain: true);
        var found = new List<Sighting>();
        var error = await Assert.ThrowsAsync<DiscoveryException>(async () =>
        {
            var source = new AddressSource(DeviceAddress.TryParse($"127.0.0.1:{printer.Port}")!);
            await foreach (var sighting in source.FindAsync(TestContext.Current.CancellationToken)) found.Add(sighting);
        });
        Assert.Equal(ServiceType.Escl, Assert.Single(found).Service.Type);
        Assert.Equal(DiscoveryError.CertificateRefused, error.Error);
        Assert.Equal(certificate.GetCertHashString(HashAlgorithmName.SHA256), error.Certificate?.Fingerprint, ignoreCase: true);
    }

    [Theory]
    [InlineData("<html/>")]
    [InlineData("not xml")]
    [InlineData("")]
    [InlineData("<!DOCTYPE a [<!ENTITY b \"c\">]><ScannerCapabilities>&b;</ScannerCapabilities>")]
    public void Only_a_scanner_description_is_accepted(string xml) => Assert.Null(ScannerIdentity.Read(Encoding.UTF8.GetBytes(xml)));

    [Theory]
    [InlineData("192.168.1.20", "192.168.1.20", null, null, null)]
    [InlineData(" printer.local:8631 ", "printer.local", 8631, null, null)]
    [InlineData("printer.local/ipp/print", "printer.local", null, "ipp/print", null)]
    [InlineData("ipps://printer.local/ipp/print/", "printer.local", null, "ipp/print", true)]
    [InlineData("ipp://printer.local:631", "printer.local", 631, null, false)]
    [InlineData("fe80::1", "[fe80::1]", null, null, null)]
    [InlineData("fe80::1%12", "[fe80::1%12]", null, null, null)]
    [InlineData("ipps://[fe80::1%12]:8631/ipp", "[fe80::1%12]", 8631, "ipp", true)]
    [InlineData("[::1]:8631", "[::1]", 8631, null, null)]
    public void Reads_what_a_user_types(string text, string host, int? port, string? path, bool? isSecure) =>
        Assert.Equal(new DeviceAddress(host, port, path, isSecure), DeviceAddress.TryParse(text));

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("http://printer.local/")]
    [InlineData("file:///c:/x")]
    [InlineData("printer.local:99999")]
    public void Refuses_what_is_not_an_address(string text) => Assert.Null(DeviceAddress.TryParse(text));

    private static bool IsIpp(ReceivedRequest request) => request.Head.StartsWith("POST", StringComparison.Ordinal);

    private static byte[] Answer(ReceivedRequest request) => !IsIpp(request)
        ? FakePrinter.Ok(Scanner)
        : FakePrinter.Ipp(IppStatus.Ok, new IppGroup(IppTag.PrinterAttributes, new IppAttributes()
            .Add("printer-uuid", IppValue.Text(IppTag.Uri, $"urn:uuid:{Uuid}"))
            .Add("printer-info", IppValue.Text(IppTag.Text, "Office"))
            .Add("printer-make-and-model", IppValue.Text(IppTag.Text, "Test 100"))))(request);

    private static async Task<IReadOnlyList<DiscoveredDevice>> FindAsync(string address)
    {
        var source = new AddressSource(DeviceAddress.TryParse(address)!);
        var sightings = new List<Sighting>();
        await foreach (var sighting in source.FindAsync(TestContext.Current.CancellationToken)) sightings.Add(sighting);
        return DeviceMerger.Merge(sightings);
    }
}
