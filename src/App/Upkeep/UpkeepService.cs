using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.App.Printing;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Upkeep;

/// <summary>
/// Helps with pages that come out wrong: a test page, and the cleanings of the print heads, which the user starts on
/// the printer. The app sends no cleaning by itself: no printer has been recorded taking one from another program.
/// </summary>
public sealed class UpkeepService
{
    /// <summary>The makers advise to let the printer rest after two or three in a row.</summary>
    private const int EnoughCleanings = 2;

    private const int LongestName = 80;

    private static readonly TimeSpan Recent = TimeSpan.FromHours(24);

    private readonly PrintersService _printers;
    private readonly PrintService _printing;
    private readonly DocumentShelf _shelf;
    private readonly UpkeepStore _store;
    private readonly TimeProvider _clock;

    internal UpkeepService(PrintersService printers, PrintService printing, DocumentShelf shelf, DataFolder folder, Action<Exception> report, TimeProvider? clock = null)
    {
        (_printers, _printing, _shelf, _clock) = (printers, printing, shelf, clock ?? TimeProvider.System);
        _store = new(folder, report);
        if (printers.KnownIds is { } known) _store.KeepOnly(known);
        printers.Removed += _store.Forget;
    }

    internal UpkeepState Read(string id) => StateOf(_store.Of(_printers.Find(id).Id));

    /// <summary>Notes the levels before the user starts the cleaning on the printer. Done again, it keeps the first levels.</summary>
    internal async Task<UpkeepState> BeginCleaningAsync(string id, CancellationToken cancellationToken)
    {
        var printer = _printers.Find(id).Id;
        if (_store.Of(printer).Started is { } started && _clock.GetUtcNow() - started.At < Recent) return Read(id);
        var levels = await ReadLevelsAsync(id, cancellationToken);
        return Save(printer, r => r with { Started = new(_clock.GetUtcNow(), levels) });
    }

    /// <summary>The user says that the cleaning is over: counts it, and compares the levels.</summary>
    internal async Task<CleaningResult> EndCleaningAsync(string id, CancellationToken cancellationToken)
    {
        var printer = _printers.Find(id).Id;
        // A second click must not count a second cleaning.
        if (_store.Of(printer).Started is not { } started) return new([], Read(id));
        var after = await ReadLevelsAsync(id, cancellationToken);
        var now = _clock.GetUtcNow();
        var state = Save(printer, r => r.Started is null ? r : r with
        {
            Started = null,
            Cleanings = [.. r.Cleanings.Where(c => IsRecent(c, now)), now],
            // The ink needs its rest again.
            RemindAt = r.RemindAt is null ? null : now + Recent,
        });
        // A level that went up is another cartridge.
        var levels = from b in started.Levels
                     let a = after.FirstOrDefault(b.IsOf)
                     where a is not null && a.Percent <= b.Percent
                     select new CleaningLevel(b.Name, b.Colors, b.Percent, a.Percent);
        return new([.. levels], state);
    }

    /// <summary>The cleaning was not done after all.</summary>
    internal UpkeepState AbandonCleaning(string id) => Save(_printers.Find(id).Id, r => r with { Started = null });

    internal UpkeepState Remind(UpkeepReminder reminder) =>
        Save(_printers.Find(reminder.Id).Id, r => r with { RemindAt = reminder.IsWanted ? _clock.GetUtcNow() + Recent : null });

    internal async Task<PrintAnswer> PrintTestPageAsync(TestPageOrder order, CancellationToken cancellationToken)
    {
        if (order.Letters is not { Length: 4 } || !order.Letters.All(char.IsAsciiLetterUpper)) throw new ArgumentException("Four capital letters are needed.", nameof(order));
        var offer = await _printing.OfferAsync(order.Id, cancellationToken);
        var hasColor = offer.Colors.Any(c => c.Color == ColorChoice.Color);
        var paper = offer.Papers.FirstOrDefault(p => p.Id == offer.Defaults.Paper) ?? offer.Papers[0];
        var choices = offer.Defaults with
        {
            Paper = paper.Id,
            Color = hasColor ? ColorChoice.Color : offer.Defaults.Color,
            Sides = SidesChoice.OneSided,
            Quality = offer.Qualities.Contains(QualityChoice.Normal) ? QualityChoice.Normal : offer.Defaults.Quality,
            Copies = 1,
            Pages = "",
            PagesPerSheet = 1,
            Orientation = OrientationChoice.Automatic,
            Scaling = ScalingChoice.ActualSize,
            IsBorderless = false,
            InkSaving = InkSavingChoice.None,
        };
        var name = order.Name.Length > LongestName ? order.Name[..LongestName] : order.Name;
        var document = _shelf.Add(name, DocumentOpener.Open(new MemoryStream(TestPage.Make(paper, order.Letters, hasColor)), cancellation: cancellationToken));
        try
        {
            return await _printing.StartAsync(new(new(document, order.Id, choices), order.IgnoresWarnings), cancellationToken);
        }
        finally
        {
            // A print that started keeps its own hold on it.
            _shelf.Remove(document);
        }
    }

    /// <summary>Empty when the printer does not answer: the user can still clean it.</summary>
    private async Task<IReadOnlyList<SupplyLevel>> ReadLevelsAsync(string id, CancellationToken cancellationToken)
    {
        await _printers.RefreshAsync(id, cancellationToken);
        var health = _printers.Current.Printers.FirstOrDefault(p => p.Id == id)?.Health;
        if (health is null or { State: HealthState.Unreachable or HealthState.Checking }) return [];
        return [.. health.Supplies.Where(s => s is { Kind: PrinterSupplyKind.Ink, Percent: not null }).Select(s => new SupplyLevel(s.Name, s.Colors, s.Percent!.Value))];
    }

    private UpkeepState Save(Guid printer, Func<UpkeepRecord, UpkeepRecord> change)
    {
        try
        {
            return StateOf(_store.Change(printer, change));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BridgeException(BridgeErrorCodes.StorageFailed, inner: ex);
        }
    }

    private UpkeepState StateOf(UpkeepRecord record)
    {
        var now = _clock.GetUtcNow();
        var recent = record.Cleanings.Count(c => IsRecent(c, now));
        return new(record.Started is { } s && IsRecent(s.At, now), recent, recent >= EnoughCleanings, record.RemindAt?.ToUnixTimeMilliseconds());
    }

    /// <summary>A date to come was written with a clock that was wrong since.</summary>
    private static bool IsRecent(DateTimeOffset date, DateTimeOffset now) => date <= now && now - date < Recent;
}
