using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

/// <summary>Reads who a printer is over IPP. Changes nothing and prints nothing.</summary>
internal sealed class IppProbe(ProbeOptions options)
{
    private static readonly string[] Identity =
    [
        "printer-uuid", "printer-dns-sd-name", "printer-info", "printer-name", "printer-make-and-model",
        "printer-serial-number", "printer-device-id",
    ];

    /// <param name="path">Tried alone when given; otherwise the usual ones are, until one answers.</param>
    /// <param name="waitTurn">Awaited before each connection.</param>
    public async Task<ProbeResult> ReadAsync(
        string host, int port, bool isSecure, string? path, CancellationToken cancellationToken, Func<Task>? waitTurn = null)
    {
        var result = new ProbeResult(null);
        foreach (var candidate in path is null ? DevicePaths.Probed : [path])
        {
            if (waitTurn is not null) await waitTurn();
            result = await ReadPathAsync(host, port, isSecure, candidate, cancellationToken);
            // The other paths are worth a try only if something speaks there.
            if (result.Service is not null || result.Error != DiscoveryError.NotAPrinter) break;
        }
        return result;
    }

    private async Task<ProbeResult> ReadPathAsync(string host, int port, bool isSecure, string path, CancellationToken cancellationToken)
    {
        using var client = new IppClient(new($"{(isSecure ? "ipps" : "ipp")}://{host}:{port}/{path}"), new()
        {
            ConnectTimeout = options.ConnectTimeout,
            AnswerTimeout = options.AnswerTimeout,
            AcceptCertificate = options.AcceptCertificate,
        });
        try
        {
            var response = await client.GetPrinterAttributesAsync(Identity, cancellationToken: cancellationToken);
            if (!response.IsSuccess || response.Printer.Count == 0) return new(null, DiscoveryError.NotAPrinter);
            string? Text(string name) => response.Printer.TryGetFirst(name, out var value) && value.AsText() is { Length: > 0 } text ? text : null;
            return new(new(isSecure ? ServiceType.Ipps : ServiceType.Ipp, port, path, DiscoveredService.NoText))
            {
                Name = Text("printer-dns-sd-name") ?? Text("printer-info") ?? Text("printer-name"),
                Model = Text("printer-make-and-model"),
                Uuid = DeviceUuid.Parse(Text("printer-uuid")),
                SerialNumber = SerialNumbers.Read(Text("printer-serial-number"), Text("printer-device-id")),
            };
        }
        catch (IppTransportException ex)
        {
            return ProbeResult.From(ex);
        }
    }
}
