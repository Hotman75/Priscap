using System.Net;
using System.Net.Sockets;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads the pages that HP printers keep about themselves (LEDM). Never writes.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
internal sealed class HpPageReader(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions options)
{
    private const int MaximumLength = 1024 * 1024, WebPort = 80;

    public static bool IsHp(string? model) =>
        model is not null && (model.StartsWith("HP ", StringComparison.OrdinalIgnoreCase) || model.StartsWith("Hewlett", StringComparison.OrdinalIgnoreCase));

    /// <summary>Fails only when cancelled.</summary>
    public async Task<HpAnswer> ReadAsync(string path, CancellationToken cancellationToken)
    {
        // A port that did not say whether it has the page may have it.
        bool hasAnswered = false, isUnsure = false, isSilent = true;
        using var client = new HttpClient(new DeviceHttp(options.ConnectTimeout, options.AcceptCertificate).CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
        // The same small server gives the scanner and these pages.
        foreach (var port in services.Where(s => s.Type == ServiceType.Escl).Select(s => s.Port).Append(WebPort).Distinct())
        {
            // One for each port: a silent one must not take the time of the next.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(options.AnswerTimeout);
            try
            {
                using var response = await client.GetAsync(new Uri($"http://{host}:{port}{path}"), HttpCompletionOption.ResponseHeadersRead, deadline.Token);
                isSilent = false;
                if (response.StatusCode == HttpStatusCode.OK && await BoundedContent.ReadAsync(response.Content, MaximumLength, deadline.Token) is { } page)
                    return new(page, HasAnswered: true, port);
                // Busy, it says nothing of what it knows.
                if (response.StatusCode < HttpStatusCode.InternalServerError) hasAnswered = true;
                else isUnsure = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or IppTransportException or OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                isUnsure |= !IsRefused(ex);
            }
        }
        return new(null, hasAnswered && !isUnsure, IsSilent: isSilent);
    }

    /// <summary>Nothing listens on that port, which is sure.</summary>
    private static bool IsRefused(Exception? ex) =>
        ex is SocketException { SocketErrorCode: SocketError.ConnectionRefused } || (ex is not null && IsRefused(ex.InnerException));
}
