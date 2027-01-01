using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PrinterApp.PrinterSim.Http;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The pages of a printer once more, encrypted as the real ones do: with a certificate they made themselves.</summary>
internal sealed class SecurePages : IDisposable
{
    private X509Certificate2? _certificate;
    private LoopbackServer? _server;

    /// <summary>Null while they are closed.</summary>
    public Uri? Address => _server is { IsListening: true } server ? server.BaseAddress : null;

    /// <param name="patience">How long the port may still be held by the previous opening.</param>
    public async Task OpenAsync(TimeSpan patience)
    {
        _certificate ??= Make();
        _server ??= new(0, (request, _) => Task.FromResult(DevicePages.Answer(request) ?? HttpResponse.Text(404, "No such page.")), _certificate);
        if (!_server.IsListening) await _server.RestartAsync(patience);
    }

    public void Close() => _server?.Stop();

    public void Dispose()
    {
        _server?.Dispose();
        _certificate?.Dispose();
    }

    private static X509Certificate2 Make()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Simulated printer", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        using var made = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(1));
        // Windows does not serve with a key that only lives in memory.
        return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null);
    }
}
