using System.Runtime.CompilerServices;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Scanning.Escl;

/// <summary>A scanner that speaks eSCL, also known as AirScan: most network scanners since about 2012.</summary>
/// <param name="service">The address of the service, for example http://192.0.2.10/eSCL.</param>
/// <param name="acceptCertificate">Decides on a certificate that Windows does not trust. Without it, such a scanner is refused.</param>
public sealed class EsclScanner(Uri service, ScanTiming? timing = null, Func<DeviceCertificate, bool>? acceptCertificate = null) : IScanner
{
    private readonly ScanTiming _timing = timing ?? new();
    private readonly EsclTransport _transport = new(service, timing ?? new(), acceptCertificate);

    public async Task<ScannerReading?> ReadStateAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await _transport.ReadStatusAsync(cancellationToken))?.Scanner;
        }
        catch (HttpRequestException ex)
        {
            return DeviceHttp.RefusedCertificate(ex) is null ? null : throw new ScanException(ScanError.CertificateRefused, ex);
        }
    }

    public async IAsyncEnumerable<ScannedPage> ScanAsync(ScanTicket ticket, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var usesFeeder = ticket.Settings.Source != ScanSource.Glass;
        var job = await new EsclStarter(_transport, _timing).StartAsync(ticket, cancellationToken);
        var pages = new EsclPages(_transport, _timing, job, usesFeeder);
        var isOver = false;
        try
        {
            for (var number = 1; await pages.NextAsync(number, cancellationToken) is { } page; number++)
            {
                yield return page;
                // The glass holds one page: asked for another, some scanners read the same one again.
                if (!usesFeeder) yield break;
            }
            isOver = true;
        }
        finally
        {
            // After an error too: a scanner left with an open scan refuses the next one for minutes.
            if (!isOver) await _transport.StopAsync(job);
        }
    }

    public void Dispose() => _transport.Dispose();
}
