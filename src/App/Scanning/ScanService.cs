using PrinterApp.App.Printers;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Status;
using PrinterApp.Devices.Registry;
using PrinterApp.Scanning;
using PrinterApp.Scanning.Escl;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Scanning;

/// <summary>Everything between the choices of the user and the pages on the desk.</summary>
public sealed class ScanService : IDisposable
{
    private readonly PrintersService _printers;
    private readonly WorkService _work;
    private readonly ScanRunner _runner;
    private readonly FeederIncidents _incidents;
    private readonly ScanTiming? _timing;
    private readonly Action<Exception> _report;

    internal ScanService(PrintersService printers, WorkService work, DataFolder folder, Action<Exception> report, ScanTiming? timing = null, TimeProvider? clock = null)
    {
        (_printers, _work, _report, _timing) = (printers, work, report, timing);
        _runner = new(report);
        _incidents = new(folder, clock ?? TimeProvider.System, report);
        work.IsReceiving = _runner.IsFilling;
        printers.Removed += _incidents.Forget;
        if (printers.KnownIds is { } known) _incidents.KeepOnly(known);
    }

    internal event Action<ScanActivity>? Changed
    {
        add => _runner.Changed += value;
        remove => _runner.Changed -= value;
    }

    /// <summary>No scan can start until the answer is disposed.</summary>
    /// <returns>Null while a scan is prepared or runs.</returns>
    internal IDisposable? TryHold() => _runner.TryReserve(PageDesk.Scan);

    internal ScanActivity Current => _runner.Current;

    /// <summary>Asks the scanner what it can do when nothing is known yet.</summary>
    internal async Task<ScanOffer> OfferAsync(string printerId, CancellationToken cancellationToken) =>
        ScanOffers.Of(await CapabilitiesAsync(printerId, cancellationToken)) ?? throw new BridgeException(BridgeErrorCodes.ScanNotPossible);

    /// <summary>Asked again and again while the screen is open: a scanner that does not answer is not an error.</summary>
    internal async Task<ScanFeeder> FeederAsync(string printerId, CancellationToken cancellationToken)
    {
        var printer = _printers.Find(printerId);
        if (!ScanTicketBuilder.Sources(printer.Capabilities).Contains(ScanSource.Feeder)) return new(FeederContent.Unknown);
        using var scanner = Scanner(printer);
        return new(await ReadFeederAsync(scanner, cancellationToken));
    }

    /// <summary>Only the preparation can be cancelled: once started, the scan has its own command for that.</summary>
    internal async Task StartAsync(ScanOrder order, CancellationToken cancellationToken)
    {
        if (order.Desk == PageDesk.Print) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        var desk = _work.Of(order.Desk);
        using var reservation = _runner.Reserve(order.Desk);
        var capabilities = await CapabilitiesAsync(order.PrinterId, cancellationToken);
        var printer = await _printers.RecognizeAsync(order.PrinterId, cancellationToken);
        var scanner = Scanner(printer);
        try
        {
            var source = order.Choices.Source ?? await FindSourceAsync(scanner, capabilities, cancellationToken);
            var ticket = ScanTicketBuilder.Build(ScanOrders.Settings(order.Choices, source), capabilities) ?? throw new BridgeException(BridgeErrorCodes.ScanNotPossible);
            cancellationToken.ThrowIfCancellationRequested();
            _runner.Start(new(scanner, ticket, desk, order.DocumentName, tidies: order.Desk == PageDesk.Scan, isFromFeeder: source != ScanSourceChoice.Glass, Diagnosis(printer), _report), order.Desk, order.PrinterId, printer.Name, source, run => Remember(printer.Id, run));
        }
        catch
        {
            scanner.Dispose();
            throw;
        }
    }

    internal void Stop() => _runner.Stop();

    internal void Dismiss(PageDesk desk) => _runner.Dismiss(desk);

    public void Dispose()
    {
        _printers.Removed -= _incidents.Forget;
        _runner.Dispose();
    }

    /// <returns>How many times the feeder failed lately when it has just done so, otherwise zero.</returns>
    private int Remember(Guid printer, ScanRun ended)
    {
        if (ended.Source == ScanSourceChoice.Glass || !_printers.IsKnown(printer)) return 0;
        if (ended is { Stage: ScanStage.Failed, Problem: ScanProblem.FeederJam or ScanProblem.FeederMisfeed })
        {
            var count = _incidents.Add(printer, ended.PagesRead);
            // Removed meanwhile: nothing of it is kept.
            if (!_printers.IsKnown(printer)) _incidents.Forget(printer);
            return count;
        }
        _incidents.AddGood(printer, ended.PagesRead);
        return 0;
    }

    private async Task<CapabilitySet> CapabilitiesAsync(string printerId, CancellationToken cancellationToken)
    {
        if (!PrinterAbilities.CanScan(_printers.Find(printerId).Services)) throw new BridgeException(BridgeErrorCodes.NoScanner);
        if (_printers.Find(printerId).Capabilities[CapabilityIds.ScanSources] is null) await _printers.ExamineAsync(printerId, cancellationToken);
        return _printers.Find(printerId).Capabilities;
    }

    private EsclScanner Scanner(RegisteredPrinter printer) =>
        printer.Hosts.FirstOrDefault() is { } host && ServiceAddresses.Escl(host, printer.Services) is { } address
            ? new(address, _timing) : throw new BridgeException(BridgeErrorCodes.NoScanner);

    private static FeederDiagnosis? Diagnosis(RegisteredPrinter printer) =>
        printer.Hosts.FirstOrDefault() is { } host
            ? new([new PrinterReasonsReader(host, printer.Services).ReadAsync, new HpAlertsReader(host, printer.Identity.Model, printer.Services).ReadAsync]) : null;

    /// <summary>The feeder when it holds sheets. Also when it is blocked: the scan then says what is wrong, instead of an empty glass.</summary>
    private static async Task<ScanSourceChoice> FindSourceAsync(IScanner scanner, CapabilitySet capabilities, CancellationToken cancellationToken)
    {
        var sources = ScanTicketBuilder.Sources(capabilities);
        if (sources.Count == 0) throw new BridgeException(BridgeErrorCodes.ScanNotPossible);
        if (!sources.Contains(ScanSource.Feeder)) return HealthReport.Same<ScanSourceChoice>(sources[0]);
        if (!sources.Contains(ScanSource.Glass)) return ScanSourceChoice.Feeder;
        return await ReadFeederAsync(scanner, cancellationToken) is FeederContent.Loaded or FeederContent.Blocked ? ScanSourceChoice.Feeder : ScanSourceChoice.Glass;
    }

    private static async Task<FeederContent> ReadFeederAsync(IScanner scanner, CancellationToken cancellationToken)
    {
        try
        {
            return (await scanner.ReadStateAsync(cancellationToken))?.Feeder switch
            {
                FeederState.Empty => FeederContent.Empty,
                FeederState.Loaded => FeederContent.Loaded,
                FeederState.Jammed or FeederState.Misfed or FeederState.Open => FeederContent.Blocked,
                _ => FeederContent.Unknown,
            };
        }
        catch (ScanException)
        {
            return FeederContent.Unknown;
        }
    }
}
