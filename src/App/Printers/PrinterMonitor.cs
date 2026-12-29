using System.Collections.Concurrent;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Status;

namespace PrinterApp.App.Printers;

/// <summary>
/// Knows how each printer is. A printer is recognized before its answers are believed: another one may
/// have taken its address since. When it no longer answers, it is looked for elsewhere on the network.
/// </summary>
/// <param name="lifetime">Ends the readings under way.</param>
public sealed class PrinterMonitor(PrinterRegistry registry, PrinterFinder finder, Action<Exception> report, CancellationToken lifetime)
{
    private readonly ConcurrentDictionary<Guid, Watch> _watches = new();

    /// <summary>What is known of a printer changed.</summary>
    public event Action? Changed;

    /// <summary>The printer was found again at another address.</summary>
    public event Action<Guid>? Moved;

    public PrinterHealth HealthOf(Guid printer) => _watches.TryGetValue(printer, out var watch) ? watch.Health : HealthReport.Checking;

    /// <summary>Asks the printer how it is. A question already on its way is shared.</summary>
    public Task RefreshAsync(Guid printer)
    {
        var watch = _watches.GetOrAdd(printer, _ => new());
        lock (watch)
        {
            if (watch.Reading is { IsCompleted: false } reading) return reading;
            return watch.Reading = Task.Run(() => ReadAsync(printer, watch), lifetime);
        }
    }

    public void Forget(Guid printer) => _watches.TryRemove(printer, out _);

    private async Task ReadAsync(Guid printer, Watch watch)
    {
        watch.Health = await AskAsync(printer, watch);
        Changed?.Invoke();
    }

    /// <summary>Makes sure that it is this printer that answers, before anything is asked of it.</summary>
    /// <returns>Null when the printer is nowhere.</returns>
    public async Task<RegisteredPrinter?> RecognizeAsync(Guid id, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } printer) return null;
        var watch = _watches.GetOrAdd(id, _ => new());
        // Where it was a moment ago, there is no need to ask the whole network.
        var there = watch.IsRecognized ? await LocateAsync(printer, finder.CheckAsync(printer, cancellationToken)) : null;
        there ??= await LocateAsync(printer, finder.FindAsync(printer, cancellationToken));
        watch.IsRecognized = there is not null;
        return there;
    }

    /// <summary>For what changes something in the printer: a doubt that is fine for a question is not here.</summary>
    /// <returns>Null when the printer is nowhere, or when nothing proves that it is this one.</returns>
    public async Task<RegisteredPrinter?> ConfirmAsync(Guid id, CancellationToken cancellationToken) =>
        await RecognizeAsync(id, cancellationToken) is { } there && (await finder.CheckAsync(there, cancellationToken)).Status == FindStatus.Found ? there : null;

    private async Task<PrinterHealth> AskAsync(Guid id, Watch watch)
    {
        if (await RecognizeAsync(id, lifetime) is not { } printer || watch.ReaderOf(printer) is not { } reader) return HealthReport.Unreachable;
        var status = await reader.ReadAsync(lifetime);
        // It was there a moment ago: it only does not say how it is, like most scanners.
        return HealthReport.Of(status.State == PrinterState.Unreachable ? status with { State = PrinterState.Unknown } : status);
    }

    private async Task<RegisteredPrinter?> LocateAsync(RegisteredPrinter printer, Task<FindResult> search)
    {
        switch (await search)
        {
            case { Status: FindStatus.Found, Device: { } device, Identity: { } identity }:
                var hasMoved = printer.Addresses.Count > 0 && device.Addresses.Count > 0 && !device.Addresses.Any(printer.Addresses.Contains);
                var now = Update(printer, () => registry.Update(printer.Id, device, identity));
                // The registry may not have been written: the printer is where it was just seen all the same.
                if (device.Addresses.Count > 0) now = now with { Addresses = device.Addresses };
                if (hasMoved) Moved?.Invoke(printer.Id);
                return now;
            // Nothing says that it is another one, as long as it is where it was.
            case { Status: FindStatus.Unconfirmed, Device: { } device } when device.Addresses.Any(printer.Addresses.Contains):
                return printer with { Addresses = device.Addresses };
            // Refused elsewhere, it says nothing of who answers where the questions would go.
            case { Status: FindStatus.CertificateRefused, IsAtFirstHost: true }:
                return printer;
            default:
                return null;
        }
    }

    private RegisteredPrinter Update(RegisteredPrinter printer, Action update)
    {
        try
        {
            update();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
        }
        return registry.Find(printer.Id) ?? printer;
    }

    private sealed class Watch
    {
        public Task? Reading { get; set; }

        /// <summary>It was where it is kept, the last time it was looked for.</summary>
        public bool IsRecognized { get; set; }

        public PrinterHealth Health { get; set; } = HealthReport.Checking;

        private PrinterStatusReader? _reader;
        private string? _place;

        /// <summary>The same one as long as the printer does not move: it remembers which services stay silent.</summary>
        public PrinterStatusReader? ReaderOf(RegisteredPrinter printer)
        {
            if (printer.Hosts.FirstOrDefault() is not { } host) return null;
            var place = $"{host} {printer.Identity.Model} {string.Join(' ', printer.Services.Select(s => $"{s.Type}:{s.Port}{s.Path}"))}";
            if (_reader is null || place != _place) (_reader, _place) = (PrinterStatusReader.For(host, printer.Services, printer.Identity.Model), place);
            return _reader;
        }
    }
}
