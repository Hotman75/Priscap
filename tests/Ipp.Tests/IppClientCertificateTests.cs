using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Ipp.Tests;

public sealed class IppClientCertificateTests : IDisposable
{
    private readonly X509Certificate2 _certificate = TestCertificate.SelfSigned();

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private string Fingerprint => _certificate.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant();

    [Fact]
    public async Task A_self_signed_certificate_is_refused_by_default()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok), _certificate);
        using var client = printer.Client();
        var error = await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        Assert.Equal(IppTransportError.CertificateRefused, error.Error);
        Assert.Equal(Fingerprint, error.Certificate?.Fingerprint);
        Assert.Empty(printer.Requests);
    }

    [Fact]
    public async Task The_caller_may_accept_the_certificate_it_knows()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok), _certificate);
        DeviceCertificate? seen = null;
        using var client = printer.Client(new() { AcceptCertificate = c => (seen = c).Fingerprint == Fingerprint });
        Assert.True((await client.GetPrinterAttributesAsync(cancellationToken: Stop)).IsSuccess);
        Assert.Equal("127.0.0.1", seen?.Host);
        Assert.Equal(_certificate.NotAfter, seen?.ExpiresAt);
    }

    [Fact]
    public async Task Another_certificate_is_still_refused()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok), _certificate);
        using var client = printer.Client(new() { AcceptCertificate = c => c.Fingerprint == new string('0', 64) });
        var error = await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        Assert.Equal(IppTransportError.CertificateRefused, error.Error);
    }

    [Fact]
    public async Task A_refusal_is_not_blamed_for_the_next_failure()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new IppClient(new($"ipps://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/ipp/print"));

        var first = Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        using (var connection = await listener.AcceptTcpClientAsync(Stop))
        await using (var secure = new SslStream(connection.GetStream()))
        {
            await Record.ExceptionAsync(() => secure.AuthenticateAsServerAsync(_certificate));
            Assert.Equal(IppTransportError.CertificateRefused, (await first).Error);
        }

        var second = Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        using (var connection = await listener.AcceptTcpClientAsync(Stop))
        {
            await connection.GetStream().WriteAsync("HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray(), Stop);
            var error = await second;
            Assert.Equal((IppTransportError.SecureConnectionFailed, null), (error.Error, error.Certificate));
        }
    }

    public void Dispose() => _certificate.Dispose();
}
