using System.Net;
using PrinterApp.Devices.Pictures;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Pages;

/// <summary>
/// Where a device shows its own settings page: the address it announces, else the usual ones.
/// Only the device is asked, whatever name it announces.
/// </summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class DevicePageFinder(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private const string Attribute = "printer-more-info";

    private readonly ProbeOptions _options = options ?? new();

    public async Task<DevicePageAnswer> FindAsync(CancellationToken cancellationToken)
    {
        // Any certificate will do: nothing is sent but the question, and the page itself is checked when it is shown.
        using var client = new HttpClient(new DeviceHttp(_options.ConnectTimeout, _ => true).CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
        var isSilent = false;
        foreach (var address in (await AnnouncedAsync(cancellationToken)).Concat(Usual()).Distinct())
        {
            switch (await AnswersAsync(client, address, cancellationToken))
            {
                case true: return new(address, false);
                case null: isSilent = true; break;
            }
        }
        return new(null, isSilent);
    }

    private IEnumerable<Uri> Usual()
    {
        if (Uri.TryCreate($"http://{host}/", UriKind.Absolute, out var open)) yield return open;
        if (Uri.TryCreate($"https://{host}/", UriKind.Absolute, out var secure)) yield return secure;
    }

    private async Task<IReadOnlyList<Uri>> AnnouncedAsync(CancellationToken cancellationToken)
    {
        if (ServiceAddresses.Ipp(host, services) is not { } printer) return [];
        using var deadline = Deadline(cancellationToken);
        try
        {
            using var client = new IppClient(printer, ServiceAddresses.IppOptions(_options));
            var response = await client.GetPrinterAttributesAsync([Attribute], cancellationToken: deadline.Token);
            return response.IsSuccess ? [.. response.Printer[Attribute].Select(v => PrinterPictureReader.OnDevice(host, v.AsText())).OfType<Uri>()] : [];
        }
        catch (Exception ex) when (ex is OperationCanceledException or IppTransportException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return [];
        }
    }

    /// <returns>Null when there was no answer in time.</returns>
    private async Task<bool?> AnswersAsync(HttpClient client, Uri address, CancellationToken cancellationToken)
    {
        using var deadline = Deadline(cancellationToken);
        try
        {
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            // A page behind a password, or that leads to another one, is a page.
            return (int)response.StatusCode < 400 || response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A connection that was not even accepted in time also ends in a cancellation, but with a cause of its own.
            return deadline.IsCancellationRequested ? null : false;
        }
    }

    private CancellationTokenSource Deadline(CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.AnswerTimeout);
        return deadline;
    }
}
