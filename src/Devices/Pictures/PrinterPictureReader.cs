using System.Net;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Pictures;

/// <summary>
/// The picture of a printer, as the printer itself gives it. Only the printer is asked, whatever
/// address it announces for its pictures.
/// </summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class PrinterPictureReader(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private const string Attribute = "printer-icons";
    private const int MaximumLength = 1024 * 1024, MaximumSide = 2048, MaximumCount = 4;

    private readonly ProbeOptions _options = options ?? new();

    /// <returns>The largest one, a PNG file; null when there is none that can be used.</returns>
    public async Task<ReadOnlyMemory<byte>?> ReadAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.AnswerTimeout);
        ReadOnlyMemory<byte>? best = null;
        var bestWidth = 0;
        try
        {
            using var client = new HttpClient(new DeviceHttp(_options.ConnectTimeout, _options.AcceptCertificate).CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
            foreach (var address in await AddressesAsync(deadline.Token))
            {
                if (await DownloadAsync(client, address, deadline.Token) is not { } file || PngHeader.Read(file.Span) is not var (width, height)) continue;
                if (width <= bestWidth || width > MaximumSide || height > MaximumSide) continue;
                (best, bestWidth) = (file, width);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IppTransportException)
        {
            // Too slow for the largest one: a smaller one will do.
            cancellationToken.ThrowIfCancellationRequested();
        }
        return best;
    }

    /// <summary>The place on the device is kept; the name of the device is not: it could lead elsewhere.</summary>
    internal static Uri? OnDevice(string host, string? announced)
    {
        if (!Uri.TryCreate(announced, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return null;
        return Uri.TryCreate($"{uri.Scheme}://{host}:{uri.Port}{uri.PathAndQuery}", UriKind.Absolute, out var address) ? address : null;
    }

    private async Task<IReadOnlyList<Uri>> AddressesAsync(CancellationToken cancellationToken)
    {
        if (ServiceAddresses.Ipp(host, services) is not { } printer) return [];
        using var client = new IppClient(printer, ServiceAddresses.IppOptions(_options));
        var response = await client.GetPrinterAttributesAsync([Attribute], cancellationToken: cancellationToken);
        return response.IsSuccess ? [.. response.Printer[Attribute].Select(v => OnDevice(host, v.AsText())).OfType<Uri>().Distinct().TakeLast(MaximumCount)] : [];
    }

    private static async Task<ReadOnlyMemory<byte>?> DownloadAsync(HttpClient client, Uri address, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.StatusCode == HttpStatusCode.OK ? await BoundedContent.ReadAsync(response.Content, MaximumLength, cancellationToken) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return null;
        }
    }
}
