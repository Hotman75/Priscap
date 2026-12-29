using System.Collections.Concurrent;
using PrinterApp.App.Printers;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>
/// Reads the ink counters around prints and writes them in the ledger. A print never waits for it,
/// but for a moment before it starts, and never shares the attention of the printer with it.
/// </summary>
/// <param name="recognize">Gives the printer at its address of now, or null when it does not answer.</param>
/// <param name="isKnown">Whether the printer was not removed.</param>
/// <param name="counted">Receives the pages counted by the printer at each reading that is kept.</param>
/// <param name="levels">Reads what is left in the cartridges.</param>
internal sealed class InkObserver(InkLedger ledger, TimeProvider clock, Func<Guid, CancellationToken, Task<RegisteredPrinter?>> recognize, Func<Guid, bool> isKnown, Action<Guid, PageCount>? counted = null, InkLevelObserver? levels = null)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    /// <summary>The last print of each printer.</summary>
    private readonly ConcurrentDictionary<Guid, Print> _prints = [];
    private PrintInkWatch? _watch;

    private PrintInkWatch Watch => LazyInitializer.EnsureInitialized(ref _watch, () => new(ReadAsync, ledger.IsSettled));

    /// <summary>Begins the reading that comes before a print, while the document is prepared.</summary>
    public BeforePrint PrepareFor(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        Watch.Stop(printer.Id);
        return new(token => ReadAsync(printer, token), cancellationToken);
    }

    /// <summary>What is read during a print cannot be told apart: it is not kept.</summary>
    /// <returns>What is left to write, which the print does not wait for.</returns>
    public Task BeginAsync(Guid printer)
    {
        var start = clock.GetUtcNow();
        _prints[printer] = new(start, null);
        return Task.Run(() => ledger.NotePrint(printer, start));
    }

    /// <param name="pages">Printed sides that came out, copies included.</param>
    public Task EndAsync(Guid printer, PrintEnding ending, long pages, CancellationToken cancellationToken)
    {
        var end = clock.GetUtcNow();
        _prints.AddOrUpdate(printer, _ => new(end, end), (_, print) => print with { End = end });
        ledger.NotePrint(printer, end, ending, pages);
        return Watch.FollowAsync(printer, cancellationToken);
    }

    /// <param name="at">When the reading of the counters began.</param>
    public async Task NoteAsync(RegisteredPrinter printer, PrinterUsage usage, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (usage.Pages is not { } pages || IsDuringPrint(printer.Id, at)) return;
        if (usage is { Drops.Count: 0, Upkeep.Count: 0 })
        {
            await NoteLevelsAsync(printer, usage, at, cancellationToken);
            return;
        }
        if (usage.Drops.Count == 0) return;
        TimeSpan? upTime = null;
        try
        {
            if (printer.UsageReader() is { } reader) upTime = await reader.ReadUpTimeAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // The counters are worth keeping without it.
        }
        if (IsDuringPrint(printer.Id, at) || !isKnown(printer.Id)) return;
        ledger.Note(printer.Id, new(at, at, clock.GetUtcNow() - upTime, _prints.GetValueOrDefault(printer.Id)?.End, pages.Number, usage.Drops));
        counted?.Invoke(printer.Id, pages);
        // Removed meanwhile: nothing of it is kept.
        if (!isKnown(printer.Id)) ledger.Forget(printer.Id);
    }

    /// <summary>The levels too, for the printers that count their ink: it takes longer, and nothing may wait for it.</summary>
    public async Task NoteWithLevelsAsync(RegisteredPrinter printer, PrinterUsage usage, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await NoteAsync(printer, usage, at, cancellationToken);
        if (usage is not { Drops.Count: 0, Upkeep.Count: 0 }) await NoteLevelsAsync(printer, usage, at, cancellationToken);
    }

    private async Task NoteLevelsAsync(RegisteredPrinter printer, PrinterUsage usage, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (levels is null || usage.Pages is not { } pages || IsDuringPrint(printer.Id, at)) return;
        await levels.NoteAsync(printer, pages, at, () => !IsDuringPrint(printer.Id, at), () => isKnown(printer.Id), cancellationToken);
    }

    private async Task ReadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await recognize(id, cancellationToken) is { } printer) await ReadAsync(printer, cancellationToken);
    }

    private async Task ReadAsync(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        if (printer.UsageReader() is not { } reader) return;
        var at = clock.GetUtcNow();
        await NoteAsync(printer, await reader.ReadAsync(cancellationToken), at, cancellationToken);
    }

    /// <summary>One goes on now, or did when the counters were read.</summary>
    private bool IsDuringPrint(Guid printer, DateTimeOffset at) =>
        _prints.TryGetValue(printer, out var print) && (print.End is not { } end || (at >= print.Start && at < end));

    /// <param name="End">Null while it goes on.</param>
    private sealed record Print(DateTimeOffset Start, DateTimeOffset? End);

    /// <summary>A reading that ends before the print starts, finished or not.</summary>
    internal sealed class BeforePrint : IAsyncDisposable
    {
        private readonly CancellationTokenSource _cancel;
        private readonly Task _reading;
        private bool _isOver;

        public BeforePrint(Func<CancellationToken, Task> read, CancellationToken cancellationToken)
        {
            _cancel = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _reading = Task.Run(() => read(_cancel.Token), CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            if (_isOver) return;
            _isOver = true;
            await Task.WhenAny(_reading, Task.Delay(Patience));
            await _cancel.CancelAsync();
            await _reading.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            _cancel.Dispose();
        }
    }
}
