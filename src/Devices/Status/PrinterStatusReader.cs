using System.Net;
using PrinterApp.Devices.Hp;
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
/// <param name="hp">Asked only when the printer stopped without a clear reason. Null for the other brands.</param>
public sealed class PrinterStatusReader(
    Uri? ipp, IPAddress? address, IppClientOptions? options = null, SnmpOptions? snmp = null, TimeProvider? clock = null, HpStopReader? hp = null)
{
    /// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
    public static PrinterStatusReader For(string host, DiscoveredDevice device, ProbeOptions? options = null, SnmpOptions? snmp = null) => new(
        ServiceAddresses.Ipp(host, device.Services),
        IPAddress.TryParse(host.Trim('[', ']'), out var address) ? address : device.Addresses.Count > 0 ? device.Addresses[0] : null,
        ServiceAddresses.IppOptions(options ?? new()),
        snmp,
        hp: HpPageReader.IsHp(device.Model) ? new(host, device.Model, device.Services, options) : null);

    /// <inheritdoc cref="For(string, DiscoveredDevice, ProbeOptions?, SnmpOptions?)"/>
    public static PrinterStatusReader For(string host, IReadOnlyList<DiscoveredService> services, string? model) => new(
        ServiceAddresses.Ipp(host, services), IPAddress.TryParse(host.Trim('[', ']'), out var address) ? address : null, ServiceAddresses.IppOptions(new()),
        hp: HpPageReader.IsHp(model) ? new(host, model, services) : null);

    /// <summary>For everything: a printer that answers badly must not hold the screen.</summary>
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(12);

    /// <summary>A page that only makes the reason clearer is not worth a long wait.</summary>
    private static readonly TimeSpan HpTimeout = TimeSpan.FromSeconds(3);

    private static readonly TimeSpan SilenceIsKept = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTimeOffset _silentUntil = DateTimeOffset.MinValue;

    public async Task<PrinterStatus> ReadAsync(CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TotalTimeout);
        var status = await ReadStandardAsync(limit.Token, cancellationToken);
        if (hp is not null && HpStop.IsUnclear(status)) status = await ExplainAsync(hp, status, limit.Token, cancellationToken);
        if (!status.IsUnexplained || status.Message is not null || IsSnmpSilent) return status;
        return status with { Message = await AskSnmpAsync(snmp => snmp.ReadAlertAsync(limit.Token), cancellationToken) };
    }

    private async Task<PrinterStatus> ReadStandardAsync(CancellationToken limit, CancellationToken caller)
    {
        var status = await ReadIppAsync(limit, caller);
        if (status is { State: not PrinterState.Unknown } && status.Supplies.Any(s => s.Percent is not null)) return status;

        var other = await ReadSnmpAsync(status, limit, caller);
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
        if (known is not null && IsSnmpSilent) return null;
        return await AskSnmpAsync(async status =>
        {
            if (known is null or { State: PrinterState.Unknown })
            {
                var read = await status.ReadAsync(limit);
                caller.ThrowIfCancellationRequested();
                return read;
            }
            var supplies = await status.ReadSuppliesAsync(limit);
            return supplies.Count > 0 && (known.Supplies.Count == 0 || supplies.Any(s => s.Percent is not null)) ? known.WithSupplies(supplies) : null;
        }, caller);
    }

    private bool IsSnmpSilent => _clock.GetUtcNow() < _silentUntil;

    /// <returns>Null when there was no usable answer.</returns>
    private async Task<T?> AskSnmpAsync<T>(Func<SnmpStatusReader, Task<T?>> read, CancellationToken caller) where T : class
    {
        if (address is null) return null;
        SnmpReader? reader = null;
        try
        {
            reader = new SnmpReader(address, snmp);
            return await read(new SnmpStatusReader(reader, _clock));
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

    private static async Task<PrinterStatus> ExplainAsync(HpStopReader hp, PrinterStatus status, CancellationToken limit, CancellationToken caller)
    {
        using var soon = CancellationTokenSource.CreateLinkedTokenSource(limit);
        soon.CancelAfter(HpTimeout);
        try
        {
            return await hp.ExplainAsync(status, soon.Token);
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            return status;
        }
    }

    private static bool IsSilent(IppTransportError error) => error is IppTransportError.NameNotFound or IppTransportError.ConnectionRefused
        or IppTransportError.Unreachable or IppTransportError.ConnectionLost or IppTransportError.Timeout;
}
