using System.Collections.Concurrent;
using PrinterApp.App.Buying;
using PrinterApp.App.Ink;
using PrinterApp.App.Refills;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>The printers of the user: which ones, how they are, and what can be done with them here.</summary>
public sealed class PrintersService : IDisposable
{
    /// <summary>Longer than any name a printer is given.</summary>
    private const int LongestName = 80;

    /// <summary>What was interrupted ends quickly; a file being written is given the time to be.</summary>
    private static readonly TimeSpan ClosingPatience = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _lifetime = new();
    private readonly ConcurrentDictionary<Task, bool> _background = new();
    private readonly Lock _gate = new();
    private readonly Action<Exception> _report;
    private readonly PrinterRegistry _registry;
    private readonly PrinterPictures _pictures;
    private readonly SelectedPrinter _selected;
    private readonly PrinterMonitor _monitor;
    private readonly PrinterExaminer _examiner;
    private readonly PrinterAdder _adder;
    private readonly ExaminationPlan _plan = new(TimeProvider.System);
    private readonly PauseReminders _reminders;
    private readonly PrintingPauses _pauses;
    private readonly InkLedger _ink;
    private readonly LevelLedger _levels;
    private readonly CartridgePrices _prices;
    private readonly OfferStore _offers;
    private readonly NotedReferences _noted;
    private readonly BuyingGuides _buying;
    private readonly RefillStore _refilled;
    private readonly RefillEstimates _refills;
    private readonly SentLog _sent;

    /// <summary>The printers that were asked for their number of pages, and did not tell it.</summary>
    private readonly ConcurrentDictionary<Guid, bool> _withoutCounter = [];
    private readonly InkObserver _inkObserver;
    private readonly TimeProvider _clock;
    private readonly PrinterResumer _resumer;
    private readonly SettingChanger _changer;

    public PrinterSearch Search { get; }

    private PageCosting Costs { get; }

    private CartridgeHistory Cartridges { get; }

    private CostComparing Comparing { get; }

    /// <summary>Raised in order, one at a time.</summary>
    public event Action<PrinterList>? Changed;

    /// <summary>The printer had moved to another address.</summary>
    public event Action<Guid>? FoundAgain;

    /// <summary>What a page costs may be told otherwise.</summary>
    public event Action<Guid>? PageCostsChanged;

    /// <summary>Raised once the printer is no longer on the list: nothing of it must be kept.</summary>
    internal event Action<Guid>? Removed;

    /// <param name="note">Told of what is changed in a printer, for the journal.</param>
    public PrintersService(DataFolder folder, ContentStore content, DeviceNetwork network, Action<Exception> report, TimeProvider? clock = null, Action<string>? note = null)
    {
        _report = report;
        _registry = new(folder, report);
        _pictures = new(folder, content, report);
        _selected = new(folder, report);
        _reminders = new(folder, report);
        _pauses = new(folder, clock ?? TimeProvider.System, report, _reminders.Of);
        _clock = clock ?? TimeProvider.System;
        _ink = new(folder, report);
        _levels = new(folder, report);
        _prices = new(folder, report, _clock);
        _offers = new(folder, report);
        _noted = new(folder, report);
        _buying = new(_noted, _clock);
        _refilled = new(folder, report);
        _refills = new(_refilled, _levels, _clock);
        _sent = new(folder, _clock, id => _registry.Find(id) is not null, report);
        Costs = new(_levels, _prices);
        Cartridges = new(_levels, _prices, Costs);
        Comparing = new(_levels, Costs, _offers);
        _levels.Changed += id => PageCostsChanged?.Invoke(id);
        // Printers that could not be read are not printers that were removed.
        if (!_registry.IsUnread)
        {
            _pauses.KeepOnly(_registry.Printers.Select(p => p.Id));
            _reminders.KeepOnly(_registry.Printers.Select(p => p.Id));
            _ink.KeepOnly(_registry.Printers.Select(p => p.Id));
            _levels.KeepOnly(_registry.Printers.Select(p => p.Id));
            _prices.KeepOnly(_registry.Printers.Select(p => p.Id));
            _offers.KeepOnly(_registry.Printers.Select(p => p.Id));
            _noted.KeepOnly(_registry.Printers.Select(p => p.Id));
            _refilled.KeepOnly(_registry.Printers.Select(p => p.Id));
            _sent.KeepOnly([.. _registry.Printers.Select(p => p.Id)]);
        }
        var finder = network.Finder(report);
        _monitor = new(_registry, finder, report, _lifetime.Token);
        _resumer = new(_monitor, _sent, _clock, note ?? (_ => { }));
        _changer = new(_monitor, _sent, _clock, note ?? (_ => { }));
        _inkObserver = new(_ink, _clock, _monitor.RecognizeAsync, id => _registry.Find(id) is not null, NotePages, new(_levels, _clock, ReadSuppliesAsync, async (printer, token) => (await UsageOf(printer, token)).Pages));
        _examiner = new(_registry, _pictures);
        _adder = new(_registry, finder, network.Probe);
        Search = new(network, _registry, report);

        _registry.Changed += _ => Publish();
        _monitor.Changed += Publish;
        _monitor.Moved += id => FoundAgain?.Invoke(id);
    }

    public PrinterList Current
    {
        get
        {
            var printers = _registry.Printers;
            var selected = printers.FirstOrDefault(p => p.Id == _selected.Id) ?? (printers is [var first, ..] ? first : null);
            return new([.. printers.Select(CardOf)], selected?.Id.ToString());
        }
    }

    public void Select(string id)
    {
        var printer = Get(id);
        _selected.Choose(printer.Id);
        Publish();
        InBackground(() => _monitor.RefreshAsync(printer.Id));
    }

    public async Task RefreshAsync(string id, CancellationToken cancellationToken)
    {
        var printer = Get(id);
        await _monitor.RefreshAsync(printer.Id).WaitAsync(cancellationToken);
        if (_monitor.HealthOf(printer.Id).State == HealthState.Unreachable)
        {
            _plan.Forget(printer.Id);
            return;
        }
        // It was off when it was added.
        if (_registry.Find(printer.Id) is { Capabilities.All.Count: 0 } && _plan.TryBegin(printer.Id))
            InBackground(() => ExamineAsync(printer.Id, _lifetime.Token));
        NoteInk(printer.Id);
        if (_registry.Find(printer.Id) is { HasInk: not null } && _pauses.TryBegin(printer.Id)) InBackground(() => CountAsync(printer.Id));
    }

    public async Task ExamineAsync(string id, CancellationToken cancellationToken)
    {
        var printer = Get(id);
        var hasAnswered = false;
        await SavingAsync(async () => hasAnswered = await ExamineAsync(printer.Id, cancellationToken));
        if (!hasAnswered) throw new BridgeException(BridgeErrorCodes.NoAnswer);
    }

    public async Task IdentifyAsync(string id, CancellationToken cancellationToken)
    {
        var printer = Get(id);
        if (!PrinterIdentifier.CanRun(printer)) throw new BridgeException(BridgeErrorCodes.CannotIdentify);
        // Another device may have taken its address: it must not be the one that rings.
        var there = await _monitor.RecognizeAsync(printer.Id, cancellationToken) ?? throw new BridgeException(BridgeErrorCodes.NoAnswer);
        if (!await PrinterIdentifier.RunAsync(there, cancellationToken)) throw new BridgeException(BridgeErrorCodes.CannotIdentify);
    }

    /// <summary>Tells the printer to go on, when it waits for that; done once it says that it does.</summary>
    public Task ContinueAsync(string id, CancellationToken cancellationToken) => _resumer.RunAsync(Get(id).Id, cancellationToken);

    /// <summary>Sets after how long the printer goes to sleep, among the delays it offers.</summary>
    public Task<SettingChange> SetSleepAsync(string id, int minutes, CancellationToken cancellationToken) =>
        _changer.SleepAfterAsync(Get(id).Id, minutes, cancellationToken);

    /// <summary>Sets how loud the keys of the printer are, among the levels it offers.</summary>
    public Task<KeySoundChange> SetKeySoundAsync(string id, KeySoundLevel level, CancellationToken cancellationToken) =>
        _changer.KeySoundAtAsync(Get(id).Id, level, cancellationToken);

    /// <summary>Sets the language of the screen of the printer, among the ones it has.</summary>
    public Task<ScreenLanguageChange> SetScreenLanguageAsync(string id, string language, CancellationToken cancellationToken) =>
        _changer.ScreenLanguageToAsync(Get(id).Id, language, cancellationToken);

    /// <summary>What was sent to the printer to change something in it.</summary>
    public SentActions ReadSent(string id) => _sent.Of(Get(id).Id);

    /// <summary>How the printer itself is set, as far as it tells. Nothing of it is kept or written down.</summary>
    public async Task<PrinterSettingList> ReadSettingsAsync(string id, CancellationToken cancellationToken)
    {
        var printer = await RecognizeAsync(id, cancellationToken);
        return printer.SettingsReader() is { } reader && await reader.ReadAsync(cancellationToken) is { HasAnswered: true } settings
            ? settings.ToList() : throw new BridgeException(BridgeErrorCodes.NoAnswer);
    }

    /// <summary>Where the ink of the printer went, as far as it tells.</summary>
    public async Task<InkUse> ReadInkUseAsync(string id, CancellationToken cancellationToken)
    {
        var printer = await RecognizeAsync(id, cancellationToken);
        var at = _clock.GetUtcNow();
        var usage = await UsageOf(printer, cancellationToken);
        if (!usage.HasAnswered) throw new BridgeException(BridgeErrorCodes.NoAnswer);
        if (usage.Upkeep.Count == 0)
        {
            // The levels are read again for it: the answer does not wait.
            InBackground(() => _inkObserver.NoteAsync(printer, usage, at, _lifetime.Token));
            var canEstimate = _levels.KnowsInkOf(printer.Id) || usage.Pages is not null && CartridgeLevel.Of(_monitor.HealthOf(printer.Id).Supplies).Any(l => l.IsInk);
            return new([], null, canEstimate ? _levels.EstimateOf(printer.Id) : null);
        }
        // What was just read counts in what is told.
        await _inkObserver.NoteAsync(printer, usage, at, cancellationToken);
        return new([.. usage.Upkeep.Select(u => new CartridgeUse(u.Colors, u.Percent))], _ink.SummaryOf(printer.Id).ToWatch(_reminders.Of(printer.Id)));
    }

    /// <summary>The ink of the last prints, from what was already read of the printer.</summary>
    public InkOfPrints ReadInkOfPrints(string id) => _ink.ReportOf(Get(id).Id, _clock.GetUtcNow());

    /// <summary>What to buy for the cartridges that are almost empty, as far as the printer or the user told.</summary>
    public async Task<SupplyReferences> ReadSupplyReferencesAsync(string id, CancellationToken cancellationToken)
    {
        var printer = Get(id).Id;
        var supplies = _monitor.HealthOf(printer).Supplies;
        return _buying.Complete(printer, supplies, await ReferenceFinder.FindAsync(supplies, () => ReadMakerReferencesAsync(id, cancellationToken)));
    }

    /// <summary>What to ask for in a shop for each cartridge, whatever is left in it.</summary>
    public async Task<BuyingGuide> ReadBuyingGuideAsync(string id, CancellationToken cancellationToken)
    {
        var more = await ReadMakerReferencesAsync(id, cancellationToken);
        var printer = Get(id);
        // Not read yet, or off a moment ago.
        if (_monitor.HealthOf(printer.Id).Supplies.Count == 0) await _monitor.RefreshAsync(printer.Id).WaitAsync(cancellationToken);
        return _buying.Read(printer.Id, printer.Identity.Model, _monitor.HealthOf(printer.Id).Supplies, more);
    }

    /// <summary>Keeps the references that the user read on the cartridges.</summary>
    public Nothing NoteReferences(string id, IReadOnlyList<ReferenceNoted> references)
    {
        var printer = Get(id).Id;
        Saving(() => _buying.Note(printer, _monitor.HealthOf(printer).Supplies, references));
        return new Nothing();
    }

    /// <summary>What may be left in the cartridges that the user refilled.</summary>
    public async Task<RefillGuide> ReadRefillsAsync(string id, CancellationToken cancellationToken)
    {
        var printer = await RecognizeAsync(id, cancellationToken);
        var pages = await CountedPagesOf(printer, cancellationToken);
        if (_monitor.HealthOf(printer.Id).Supplies.Count == 0) await _monitor.RefreshAsync(printer.Id).WaitAsync(cancellationToken);
        return _refills.Read(printer.Id, _monitor.HealthOf(printer.Id).Supplies, pages);
    }

    /// <summary>The refilled cartridges that are almost empty. The printer is not asked when there is none to follow.</summary>
    public async Task<RefillGuide> ReadEndingRefillsAsync(string id, CancellationToken cancellationToken)
    {
        if (!_refills.HasAny(Get(id).Id)) return new([], CanCount: true);
        var guide = await ReadRefillsAsync(id, cancellationToken);
        return guide with { Cartridges = [.. guide.Cartridges.Where(c => c.Estimate is { IsEnding: true })] };
    }

    /// <summary>Starts counting from now for a cartridge that was just refilled, or stops.</summary>
    public async Task<Nothing> NoteRefillAsync(RefillNoted noted, CancellationToken cancellationToken)
    {
        if (!noted.IsRefilled)
        {
            var id = Get(noted.Id).Id;
            Saving(() => _refills.Stop(id, noted.Key));
            return new Nothing();
        }
        var printer = await RecognizeAsync(noted.Id, cancellationToken);
        var pages = await CountedPagesOf(printer, cancellationToken);
        // What is known may date from before the cartridge was put back.
        await _monitor.RefreshAsync(printer.Id).WaitAsync(cancellationToken);
        var supplies = _monitor.HealthOf(printer.Id).Supplies;
        if (supplies.Count == 0) throw new BridgeException(BridgeErrorCodes.NoAnswer);
        Saving(() => _refills.Note(printer.Id, noted.Key, supplies, pages));
        // Removed meanwhile: it was forgotten before this was written.
        if (!IsKnown(printer.Id)) _refilled.Forget(printer.Id);
        return new Nothing();
    }

    private async Task<PageCount?> CountedPagesOf(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var usage = await UsageOf(printer, cancellationToken);
        return usage.HasAnswered ? usage.Pages : throw new BridgeException(BridgeErrorCodes.NoAnswer);
    }

    internal string? ModelOf(string id) => Get(id).Identity.Model;

    private async Task<CartridgeReferences> ReadMakerReferencesAsync(string id, CancellationToken cancellationToken)
    {
        // What the names say is still worth telling.
        if (await _monitor.RecognizeAsync(Get(id).Id, cancellationToken) is not { } printer) return new([], HasAnswered: false);
        return await new HpCartridgeReferences(printer.Hosts.First(), printer.Identity.Model, printer.Services).ReadAsync(cancellationToken);
    }

    /// <summary>What a page costs with each cartridge, from what was already read of the printer.</summary>
    public PageCosts ReadPageCosts(string id)
    {
        var printer = Get(id);
        return CostsOf(printer.Id, _monitor.HealthOf(printer.Id).Supplies);
    }

    /// <param name="amount">Null to forget the price.</param>
    /// <returns>The costs with that price.</returns>
    public PageCosts SetCartridgePrice(string id, string cartridge, double? amount)
    {
        var printer = Get(id);
        var supplies = _monitor.HealthOf(printer.Id).Supplies;
        Saving(() => Costs.SetPrice(printer.Id, supplies, cartridge, amount));
        PageCostsChanged?.Invoke(printer.Id);
        return CostsOf(printer.Id, supplies);
    }

    /// <summary>The cartridges that followed one another, from what was already read of the printer.</summary>
    public CartridgeLog ReadCartridgeLog(string id)
    {
        var printer = Get(id);
        return Cartridges.Of(printer.Id, _monitor.HealthOf(printer.Id).Supplies);
    }

    /// <param name="since">When that cartridge was put in, as the log tells it.</param>
    /// <param name="amount">Null to forget the price.</param>
    /// <returns>The log with that price.</returns>
    public CartridgeLog SetStayPrice(string id, string cartridge, long since, double? amount)
    {
        var printer = Get(id);
        var supplies = _monitor.HealthOf(printer.Id).Supplies;
        Saving(() => Cartridges.SetPrice(printer.Id, supplies, cartridge, since, amount));
        PageCostsChanged?.Invoke(printer.Id);
        return Cartridges.Of(printer.Id, supplies);
    }

    /// <summary>What the cartridges cost each month, next to the offers that the user typed.</summary>
    public CostComparison ReadCostComparison(string id)
    {
        var printer = Get(id);
        return Comparing.Of(printer.Id, _monitor.HealthOf(printer.Id).Supplies, _withoutCounter.GetValueOrDefault(printer.Id));
    }

    /// <returns>The comparison with these offers.</returns>
    public CostComparison SetCostOffers(string id, CostOffers offers)
    {
        var printer = Get(id);
        Saving(() => Comparing.SetOffers(printer.Id, offers));
        return ReadCostComparison(id);
    }

    private PageCosts CostsOf(Guid id, IReadOnlyList<PrinterSupply> supplies) => Costs.Of(id, supplies, _withoutCounter.GetValueOrDefault(id));

    /// <returns>Null when the printer is at work or did not answer, or when it is stopped: a cartridge may be out.</returns>
    private async Task<IReadOnlyList<PrinterSupply>?> ReadSuppliesAsync(Guid id, CancellationToken cancellationToken)
    {
        await _monitor.RefreshAsync(id).WaitAsync(cancellationToken);
        var health = _monitor.HealthOf(id);
        return health.State is HealthState.Busy or HealthState.Stopped or HealthState.Unreachable or HealthState.Checking ? null : health.Supplies;
    }

    /// <summary>To dispose before the print starts. Null for a printer without ink.</summary>
    internal InkObserver.BeforePrint? ReadInkBeforePrint(RegisteredPrinter printer, CancellationToken cancellationToken) =>
        printer.HasInk == true ? _inkObserver.PrepareFor(printer, cancellationToken) : null;

    /// <summary>To call when a print starts.</summary>
    internal void NoteInkOfPrint(RegisteredPrinter printer)
    {
        if (printer.HasInk != true) return;
        var writing = _inkObserver.BeginAsync(printer.Id);
        InBackground(() => writing);
    }

    /// <summary>To call when a print is over, however it ended.</summary>
    /// <param name="pages">Printed sides that came out, copies included.</param>
    internal void NoteInkAfterPrint(string id, PrintEnding ending, int pages)
    {
        if (Guid.TryParse(id, out var known) && _registry.Find(known) is { HasInk: true }) InBackground(() => _inkObserver.EndAsync(known, ending, pages, _lifetime.Token));
    }

    /// <param name="days">Null to stop.</param>
    public void RemindOfPauses(string id, int? days)
    {
        var printer = Get(id);
        Saving(() => _reminders.Set(printer.Id, days));
        Publish();
    }

    public void MarkPauseRead(string id)
    {
        _pauses.MarkRead(Get(id).Id);
        Publish();
    }

    public void Rename(string id, string name)
    {
        var printer = Get(id);
        name = name.Trim();
        if (name.Length is 0 or > LongestName) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        Saving(() => _registry.Rename(printer.Id, name));
    }

    public void Remove(string id)
    {
        var printer = Get(id);
        Saving(() => _registry.Remove(printer.Id));
        _monitor.Forget(printer.Id);
        _plan.Forget(printer.Id);
        _pauses.Forget(printer.Id);
        _reminders.Forget(printer.Id);
        _ink.Forget(printer.Id);
        _levels.Forget(printer.Id);
        _prices.Forget(printer.Id);
        _offers.Forget(printer.Id);
        _noted.Forget(printer.Id);
        _refilled.Forget(printer.Id);
        _sent.Forget(printer.Id);
        _withoutCounter.TryRemove(printer.Id, out _);
        _pictures.Forget(printer.Id);
        Removed?.Invoke(printer.Id);
        Search.Announce();
    }

    /// <param name="foundId">From the last search.</param>
    public Task<string> AddFoundAsync(string foundId, CancellationToken cancellationToken) =>
        Search.Find(foundId) is { } device ? AddAsync(() => _adder.AddAsync(device, cancellationToken)) : throw new BridgeException(BridgeErrorCodes.PrinterGone);

    public Task<string> AddAtAsync(string typed, CancellationToken cancellationToken) => AddAsync(() => _adder.AddAtAsync(typed, cancellationToken));

    public void Dispose()
    {
        Search.Dispose();
        _lifetime.Cancel();
        Task.WhenAll(_background.Keys).Wait(ClosingPatience);
    }

    private async Task<string> AddAsync(Func<Task<Guid>> add)
    {
        var id = Guid.Empty;
        await SavingAsync(async () => id = await add());
        _plan.TryBegin(id);
        _selected.Choose(id);
        Publish();
        Search.Announce();
        InBackground(async () =>
        {
            await _monitor.RefreshAsync(id);
            NoteInk(id);
            await ExamineAsync(id, _lifetime.Token);
        });
        return id.ToString();
    }

    private async Task<bool> ExamineAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            // Recognized first: the answers of another device would be kept as those of this one.
            return await _monitor.RecognizeAsync(id, cancellationToken) is { } printer && await _examiner.ExamineAsync(printer, cancellationToken);
        }
        finally
        {
            // The picture is not in the registry.
            Publish();
        }
    }

    /// <summary>After a print too: a pause begins with it, even if the application is closed until the next one.</summary>
    private void NotePages(Guid id, PageCount pages)
    {
        // Removed meanwhile: nothing of it is kept.
        if (_registry.Find(id) is not null && _pauses.Note(id, pages)) Publish();
    }

    private async Task CountAsync(Guid id)
    {
        PageCount? pages = null;
        try
        {
            if (await _monitor.RecognizeAsync(id, _lifetime.Token) is not { } printer) return;
            var at = _clock.GetUtcNow();
            var usage = await UsageOf(printer, _lifetime.Token);
            pages = usage.Pages;
            InBackground(() => _inkObserver.NoteWithLevelsAsync(printer, usage, at, _lifetime.Token));
            // Toner does not dry: a pause costs nothing.
            if (pages is not null && _registry.Find(id) is { HasInk: true }) NotePages(id, pages);
        }
        finally
        {
            _pauses.End(id, hasSucceeded: pages is not null);
        }
    }

    private async Task<PrinterUsage> UsageOf(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var usage = printer.UsageReader() is { } reader ? await reader.ReadAsync(cancellationToken) : PrinterUsage.Unknown;
        if (!usage.HasAnswered) return usage;
        var isMissing = usage.Pages is null;
        var wasMissing = _withoutCounter.GetValueOrDefault(printer.Id);
        _withoutCounter[printer.Id] = isMissing;
        if (isMissing != wasMissing) PageCostsChanged?.Invoke(printer.Id);
        return usage;
    }

    /// <summary>Remembered, for the times when the printer is off.</summary>
    private void NoteInk(Guid id)
    {
        var kinds = _monitor.HealthOf(id).Supplies.Select(s => s.Kind).ToHashSet();
        if (!kinds.Contains(PrinterSupplyKind.Ink) && !kinds.Contains(PrinterSupplyKind.Toner)) return;
        try
        {
            _registry.SetHasInk(id, kinds.Contains(PrinterSupplyKind.Ink));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    private PrinterCard CardOf(RegisteredPrinter printer) => new(
        printer.Id.ToString(), printer.Name, printer.Identity.Model, printer.Hosts.FirstOrDefault(),
        PrinterAbilities.Of(printer.Services, printer.Capabilities), _pictures.AddressOf(printer.Id), _monitor.HealthOf(printer.Id),
        printer.HasInk, printer.HasInk == true ? _pauses.Of(printer.Id) : null);

    internal RegisteredPrinter Find(string id) => Get(id);

    internal bool IsKnown(Guid id) => _registry.Find(id) is not null;

    /// <summary>Null when the list could not be read: nothing says then that a printer is gone.</summary>
    internal IReadOnlyList<Guid>? KnownIds => _registry.IsUnread ? null : [.. _registry.Printers.Select(p => p.Id)];

    /// <summary>The printer, after making sure that the device at its address is the right one.</summary>
    internal async Task<RegisteredPrinter> RecognizeAsync(string id, CancellationToken cancellationToken) =>
        await _monitor.RecognizeAsync(Get(id).Id, cancellationToken) ?? throw new BridgeException(BridgeErrorCodes.NoAnswer);

    private RegisteredPrinter Get(string id) =>
        Guid.TryParse(id, out var known) && _registry.Find(known) is { } printer ? printer : throw new BridgeException(BridgeErrorCodes.PrinterGone);

    private static void Saving(Action change)
    {
        try
        {
            change();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BridgeException(BridgeErrorCodes.StorageFailed, inner: ex);
        }
    }

    private static async Task SavingAsync(Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BridgeException(BridgeErrorCodes.StorageFailed, inner: ex);
        }
    }

    private void Publish()
    {
        lock (_gate) Changed?.Invoke(Current);
    }

    private void InBackground(Func<Task> work)
    {
        var task = Task.Run(() => RunAsync(work));
        _background[task] = true;
        _ = task.ContinueWith(done => _background.TryRemove(done, out _), TaskScheduler.Default);
    }

    /// <summary>Never fails.</summary>
    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _report(ex);
        }
    }
}
