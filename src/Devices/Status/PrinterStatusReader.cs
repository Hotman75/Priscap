using System.Net;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;
using PrinterApp.Snmp;

namespace PrinterApp.Devices.Status;

/// <summary>
/// Asks a printer how it is. IPP first; SNMP only for what IPP did not tell: many printers know
/// their levels and only say them there. Only reads.
/// </summary>
/// <param name="ipp">Null when the device has no such service.</param>
public sealed class PrinterStatusReader(Uri? ipp, IPAddress? address, IppClientOptions? options = null, SnmpOptions? snmp = null, TimeProvider? clock = null)
{
    /// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
    public static PrinterStatusReader For(string host, DiscoveredDevice device, ProbeOptions? options = null, SnmpOptions? snmp = null) => new(
        ServiceAddresses.Ipp(host, device.Services),
        IPAddress.TryParse(host.Trim('[', ']'), out var address) ? address : device.Addresses.Count > 0 ? device.Addresses[0] : null,
        ServiceAddresses.IppOptions(options ?? new()),
        snmp);

    /// <inheritdoc cref="For(string, DiscoveredDevice, ProbeOptions?, SnmpOptions?)"/>
    public static PrinterStatusReader For(string host, IReadOnlyList<DiscoveredService> services) => new(
        ServiceAddresses.Ipp(host, services), IPAddress.TryParse(host.Trim('[', ']'), out var address) ? address : null, ServiceAddresses.IppOptions(new()));

    /// <summary>For everything: a printer that answers badly must not hold the screen.</summary>
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(12);

    private static readonly TimeSpan SilenceIsKept = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTimeOffset _silentUntil = DateTimeOffset.MinValue;

    public async Task<PrinterStatus> ReadAsync(CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TotalTimeout);
        var status = await ReadIppAsync(limit.Token, cancellationToken);
        if (status is { State: not PrinterState.Unknown } && status.Supplies.Any(s => s.Percent is not null)) return status;

        var other = await ReadSnmpAsync(status, limit.Token, cancellationToken);
        if (other is { State: not PrinterState.Unknown }) return status?.CompletedBy(other) ?? other;
        return status ?? other ?? PrinterStatus.Empty(PrinterState.Unreachable, _clock.GetUtcNow());
    }

    /// <returns>Null when nobody answers in time.</returns>
    private async Task<PrinterStatus?> ReadIppAsync(CancellationToken limit, CancellationToken caller)
    {
        if (ipp is null) return null;
        using var client = new IppClient(ipp, options);
        try
        {
            var response = await client.GetPrinterAttributesAsync(IppStatusReader.Attributes, cancellationToken: limit);
            return response.IsSuccess ? IppStatusReader.Read(response.Printer, _clock.GetUtcNow()) : PrinterStatus.Empty(PrinterState.Unknown, _clock.GetUtcNow());
        }
        catch (IppTransportException ex)
        {
            return IsSilent(ex.Error) ? null : PrinterStatus.Empty(PrinterState.Unknown, _clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <param name="known">What IPP said: its state is kept, its missing levels are completed.</param>
    private async Task<PrinterStatus?> ReadSnmpAsync(PrinterStatus? known, CancellationToken limit, CancellationToken caller)
    {
        // Many printers have it turned off: asking each time would slow down every reading.
        if (address is null || (known is not null && _clock.GetUtcNow() < _silentUntil)) return null;
        SnmpReader? reader = null;
        try
        {
            reader = new SnmpReader(address, snmp);
            var status = new SnmpStatusReader(reader, _clock);
            if (known is null or { State: PrinterState.Unknown })
            {
                var read = await status.ReadAsync(limit);
                caller.ThrowIfCancellationRequested();
                return read;
            }
            var supplies = await status.ReadSuppliesAsync(limit);
            return supplies.Count > 0 && (known.Supplies.Count == 0 || supplies.Any(s => s.Percent is not null)) ? known.WithSupplies(supplies) : null;
        }
        catch (Exception ex) when (ex is SnmpException or System.Net.Sockets.SocketException || (ex is OperationCanceledException && !caller.IsCancellationRequested))
        {
            if (reader is not { HasAnswered: true }) _silentUntil = _clock.GetUtcNow() + SilenceIsKept;
            return null;
        }
        finally
        {
            reader?.Dispose();
        }
    }

    private static bool IsSilent(IppTransportError error) => error is IppTransportError.NameNotFound or IppTransportError.ConnectionRefused
        or IppTransportError.Unreachable or IppTransportError.ConnectionLost or IppTransportError.Timeout;
}
