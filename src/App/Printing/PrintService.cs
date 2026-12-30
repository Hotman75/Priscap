using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Status;
using PrinterApp.Ipp.Client;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Settings;

namespace PrinterApp.App.Printing;

/// <summary>Everything between an open document and the last page out of the printer.</summary>
public sealed class PrintService : IDisposable
{
    private readonly PrintersService _printers;
    private readonly DocumentShelf _shelf;
    private readonly PreviewPublisher _previews;
    private readonly InkGainReader _gains;
    /// <summary>A long document must not take the whole processor.</summary>
    private readonly SemaphoreSlim _drawing = new(2);
    private readonly PrintRunner _runner;
    private readonly PrintTiming? _timing;
    private IReadOnlyList<string> _documentIds = [];

    internal PrintService(PrintersService printers, DocumentShelf shelf, ContentStore content, Action<Exception> report, PrintTiming? timing = null)
    {
        _printers = printers;
        _shelf = shelf;
        _previews = new(content, shelf, _drawing);
        _gains = new(_drawing);
        _runner = new(report);
        _runner.Ended += printers.NoteInkAfterPrint;
        _runner.Changed += activity =>
        {
            if (activity.Run?.Stage != PrintStage.Completed) return;
            foreach (var id in _documentIds) Printed?.Invoke(id);
        };
        _timing = timing;
    }

    internal event Action<PrintActivity>? Changed
    {
        add => _runner.Changed += value;
        remove => _runner.Changed -= value;
    }

    /// <summary>Raised with a document that was printed, alone or joined to others, to its end, from any thread, once or more.</summary>
    internal event Action<string>? Printed;

    /// <summary>No print can start until the answer is disposed.</summary>
    /// <returns>Null while a print is prepared or runs.</returns>
    internal IDisposable? TryHold() => _runner.TryReserve();

    internal PrintActivity Current => _runner.Current;

    /// <summary>Asks the printer what it can do when nothing is known yet.</summary>
    internal async Task<PrintOffer> OfferAsync(string printerId, CancellationToken cancellationToken)
    {
        if (_printers.Find(printerId).Capabilities[CapabilityIds.PrintFormats] is null) await _printers.ExamineAsync(printerId, cancellationToken);
        return PrintOffers.Of(Known(_printers.Find(printerId)));
    }

    internal Task<PrintPreview> PreviewAsync(PrintRequest request, CancellationToken cancellationToken)
    {
        var turn = _previews.TakeTurn();
        return Task.Run(() => Preview(request, turn, cancellationToken), cancellationToken);
    }

    private PrintPreview Preview(PrintRequest request, long turn, CancellationToken cancellationToken)
    {
        using var loan = _shelf.Borrow(request.DocumentId);
        var print = PrintPlanner.Plan(loan.Document, request.Choices, Known(_printers.Find(request.PrinterId)), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var paper = print.Recipe.Settings.Paper;
        return new PrintPreview(
            paper.Width / 100.0, paper.Height / 100.0,
            _previews.Publish(request.DocumentId, turn, print),
            print.PageCount,
            [.. print.Recipe.Adapted.Select(s => HealthReport.Same<PrintSettingKind>(s))],
            HealthReport.Same<ProofLevel>(print.Recipe.Color.Evidence),
            !print.Recipe.HasOneSidePerJob);
    }

    /// <summary>For one sheet of the preview, counted from 0.</summary>
    internal Task<InkGainAnswer> InkGainAsync(InkGainRequest request, CancellationToken cancellationToken) => Task.Run(() =>
    {
        using var loan = _shelf.Borrow(request.Print.DocumentId);
        var print = PrintPlanner.Plan(loan.Document, request.Print.Choices, Known(_printers.Find(request.Print.PrinterId)), cancellationToken);
        return new InkGainAnswer(_gains.PercentOf(loan.Document, print, request.Sheet, cancellationToken));
    }, cancellationToken);

    /// <summary>Only the preparation can be cancelled: once started, the print has its own command for that.</summary>
    internal async Task<PrintAnswer> StartAsync(PrintOrder order, CancellationToken cancellationToken)
    {
        using var reservation = _runner.Reserve();
        var request = order.Print;
        var printer = await _printers.RecognizeAsync(request.PrinterId, cancellationToken);
        await using var ink = _printers.ReadInkBeforePrint(printer, cancellationToken);
        var task = await Task.Run(() => Prepare(request, printer, cancellationToken), cancellationToken);
        try
        {
            // From here on, the printer only hears of the print.
            if (ink is not null) await ink.DisposeAsync();
            if (!order.IgnoresWarnings && await WarningsAsync(task, printer, cancellationToken) is { } warnings)
            {
                task.Dispose();
                return warnings;
            }
            cancellationToken.ThrowIfCancellationRequested();
            _printers.NoteInkOfPrint(printer);
            _documentIds = task.DocumentIds;
            _runner.Start(task, request.PrinterId, printer.Name);
            return new(true, null, []);
        }
        catch
        {
            task.Dispose();
            throw;
        }
    }

    internal void Cancel() => _runner.Cancel();

    internal void Dismiss() => _runner.Dismiss();

    public void Dispose()
    {
        _runner.Dispose();
        _gains.Dispose();
        _drawing.Dispose();
    }

    private PrintTask Prepare(PrintRequest request, RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var address = printer.Hosts.FirstOrDefault() is { } host ? ServiceAddresses.Ipp(host, printer.Services) : null;
        if (address is null) throw new BridgeException(BridgeErrorCodes.NoPrintFormat);
        var loan = _shelf.Borrow(request.DocumentId);
        try
        {
            return new(loan, new IppClient(address), PrintPlanner.Plan(loan.Document, request.Choices, Known(printer), cancellationToken), _timing);
        }
        catch
        {
            loan.Dispose();
            throw;
        }
    }

    /// <returns>Null when nothing stands in the way.</returns>
    private static async Task<PrintAnswer?> WarningsAsync(PrintTask task, RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var status = await PrinterStatusReader.For(printer.Hosts.First(), printer.Services, printer.Identity.Model).ReadAsync(cancellationToken);
        var readiness = PrintReadiness.Of(status, task.Recipe.Settings.Paper);
        if (!readiness.IsReachable) throw new BridgeException(BridgeErrorCodes.NoAnswer);
        try
        {
            var check = await task.CheckAsync(cancellationToken);
            return readiness.IsReady && check.Ignored.Count == 0 ? null : Answer(check.Ignored);
        }
        catch (PrintException ex) when (!readiness.IsReady && ex.Error is not (PrintError.Unreachable or PrintError.ContactLost))
        {
            // The printer refuses because of what it already complains of, which says better what to do.
            return Answer([]);
        }
        catch (PrintException ex)
        {
            throw new BridgeException(ex.Error switch
            {
                PrintError.Unreachable or PrintError.ContactLost => BridgeErrorCodes.NoAnswer,
                PrintError.FormatRefused => BridgeErrorCodes.NoPrintFormat,
                PrintError.Busy => BridgeErrorCodes.PrinterBusy,
                PrintError.NotAccepting => BridgeErrorCodes.PrinterNotAccepting,
                PrintError.NotAllowed => BridgeErrorCodes.PrintNotAllowed,
                PrintError.SettingsRefused => BridgeErrorCodes.PrintSettingsRefused,
                _ => BridgeErrorCodes.PrintRefused,
            }, inner: ex);
        }

        PrintAnswer Answer(IEnumerable<PrintSetting> ignored) => new(
            false,
            readiness.IsReady ? null : HealthReport.Of(status with { Conditions = readiness.Obstacles }),
            [.. ignored.Select(s => HealthReport.Same<PrintSettingKind>(s))]);
    }

    private static CapabilitySet Known(RegisteredPrinter printer) => ModelTrials.Complete(printer.Capabilities, printer.Identity.Model);
}
