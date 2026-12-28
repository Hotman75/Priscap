using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PrinterApp.Ipp.Client;

/// <summary>
/// HTTP to one device: no redirection, no proxy, no cookie and no identifier, so that a request
/// reaches the device it was meant for and nothing else.
/// </summary>
public sealed class DeviceHttp(TimeSpan connectTimeout, Func<DeviceCertificate, bool>? acceptCertificate)
{
    /// <summary>The certificate whose refusal made this exchange fail, or null when it failed for another reason.</summary>
    public static DeviceCertificate? RefusedCertificate(Exception? failure)
    {
        for (; failure is not null; failure = failure.InnerException)
        {
            if (failure is CertificateRefusedException refusal) return refusal.Certificate;
        }
        return null;
    }

    public SocketsHttpHandler CreateHandler(string host) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        Credentials = null,
        ConnectTimeout = connectTimeout,
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(15),
        SslOptions = new SslClientAuthenticationOptions
        {
            RemoteCertificateValidationCallback = (_, certificate, _, errors) => Check(host, certificate, errors),
            // Checking a certificate must not send requests to the Internet.
            CertificateChainPolicy = new X509ChainPolicy
            {
                DisableCertificateDownloads = true,
                RevocationMode = X509RevocationMode.NoCheck,
            },
        },
    };

    private bool Check(string host, X509Certificate? certificate, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None) return true;
        if (certificate is null) return false;
        var seen = new DeviceCertificate(
            host,
            certificate.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant(),
            certificate is X509Certificate2 full ? full.NotAfter : DateTimeOffset.MinValue);
        // Carried by the failure itself: several exchanges may share this object.
        return acceptCertificate?.Invoke(seen) == true ? true : throw new CertificateRefusedException(seen);
    }
}
