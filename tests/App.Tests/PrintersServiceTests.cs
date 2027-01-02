using System.Net;
using System.Runtime.CompilerServices;
using PrinterApp.App.Printers;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Tests.Tools;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

/// <summary>The printers of the user, with simulated ones that answer over the network of this machine.</summary>
public sealed class PrintersServiceTests : SimulatorTest
{
    private readonly TemporaryFolder _folder = new();
    private readonly List<PrintersService> _open = [];
    private readonly ContentStore _content = new();
    private IReadOnlyList<IDiscoverySource> _announced = [];
    private Func<DeviceAddress, IDiscoverySource> _probe = address => new AddressSource(address);

    protected override void Dispose(bool isDisposing)
    {
        foreach (var service in _open) service.Dispose();
        _folder.Dispose();
        base.Dispose(isDisposing);
    }

    [Fact]
    public async Task A_printer_added_by_its_address_shows_what_it_can_do_its_state_and_its_picture()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        var card = await UntilAsync(service, c => c.Health.State == HealthState.Ready && c.PictureUrl is not null && c.Abilities.Contains(PrinterAbility.TwoSided));

        Assert.Equal((id, id), (card.Id, service.Current.SelectedId));
        Assert.Contains("5740", card.Model, StringComparison.Ordinal);
        PrinterAbility[] expected = [PrinterAbility.Print, PrinterAbility.Color, PrinterAbility.Scan, PrinterAbility.Feeder, PrinterAbility.Identify];
        Assert.All(expected, ability => Assert.Contains(ability, card.Abilities));
        Assert.NotEmpty(card.Health.Supplies);
        Assert.NotEmpty(card.Health.Trays);
    }

    [Fact]
    public async Task Everything_is_still_there_after_a_restart()
    {
        var first = Open();
        var hp = await first.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(first, c => c.PictureUrl is not null && c.Abilities.Contains(PrinterAbility.TwoSided));
        await first.AddAtAsync(AddressOf("printer"), Cancel);
        first.Select(hp);
        first.Rename(hp, "  Upstairs ");
        first.Dispose();

        var list = Open().Current;
        Assert.Equal((2, hp), (list.Printers.Count, list.SelectedId));
        var card = list.Printers.Single(p => p.Id == hp);
        Assert.Equal(("Upstairs", HealthState.Checking), (card.Name, card.Health.State));
        Assert.NotNull(card.PictureUrl);
        Assert.Contains(PrinterAbility.TwoSided, card.Abilities);
    }

    [Theory]
    [InlineData("not an address!", BridgeErrorCodes.AddressInvalid)]
    [InlineData("127.0.0.1:1", BridgeErrorCodes.NoAnswer)]
    public async Task An_address_that_leads_nowhere_is_explained(string typed, string code)
    {
        var service = Open();
        Assert.Equal(code, (await Assert.ThrowsAsync<BridgeException>(() => service.AddAtAsync(typed, Cancel))).Code);
        Assert.Empty(service.Current.Printers);
    }

    [Fact]
    public async Task A_printer_that_goes_away_and_comes_back_is_followed()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Health.State == HealthState.Ready);
        var device = Simulator.Devices.Single(d => d.Name == "hp");

        await device.ChangeAsync(Scenario.Offline);
        await service.RefreshAsync(id, Cancel);
        Assert.Equal(HealthState.Unreachable, service.Current.Printers.Single().Health.State);

        await device.ChangeAsync(Scenario.TrayEmpty);
        await service.RefreshAsync(id, Cancel);
        var health = service.Current.Printers.Single().Health;
        Assert.Equal(HealthState.Stopped, health.State);
        Assert.NotEmpty(health.Causes);
    }

    [Fact]
    public async Task A_printer_that_moved_is_found_again_and_it_is_said()
    {
        var here = await AskAsync("hp");
        // Nobody answers at this address of the machine.
        _announced = [new FakeSource(here with { Addresses = [IPAddress.Parse("127.0.0.9")] })];
        var before = Open();
        before.Search.Start(isWide: false);
        var found = await FoundAsync(before);
        var id = await before.AddFoundAsync(found.Id, Cancel);
        before.Dispose();

        _announced = [new FakeSource(here)];
        var after = Open();
        var moved = new List<Guid>();
        after.FoundAgain += moved.Add;
        await after.RefreshAsync(id, Cancel);

        var card = Assert.Single(after.Current.Printers);
        Assert.Equal(("127.0.0.1", HealthState.Ready), (card.Address, card.Health.State));
        Assert.Equal([Guid.Parse(id)], moved);
    }

    [Fact]
    public async Task A_neighbour_at_the_known_address_is_not_taken_for_the_printer()
    {
        var hp = await AskAsync("hp");
        var neighbour = await AskAsync("printer");
        _announced = [new FakeSource(hp with { Services = neighbour.Services })];
        var service = Open();
        service.Search.Start(isWide: false);
        // What it announces and what it answers disagree: only its answers count once it is kept.
        var id = await service.AddFoundAsync((await FoundAsync(service)).Id, Cancel);
        _announced = [];
        await service.RefreshAsync(id, Cancel);
        var card = service.Current.Printers.Single();
        Assert.Equal((HealthState.Unreachable, null), (card.Health.State, card.PictureUrl));
        Assert.DoesNotContain(PrinterAbility.TwoSided, card.Abilities);
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => service.ExamineAsync(id, Cancel))).Code);
    }

    [Fact]
    public async Task Another_device_that_takes_the_address_while_the_app_runs_is_left_alone()
    {
        var hp = await AskAsync("hp");
        var neighbour = await AskAsync("printer");
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Health.State == HealthState.Ready && c.Abilities.Contains(PrinterAbility.Identify));

        _probe = _ => new FakeSource(neighbour with { Addresses = hp.Addresses, Services = hp.Services });
        await service.RefreshAsync(id, Cancel);
        Assert.Equal(HealthState.Unreachable, service.Current.Printers.Single().Health.State);
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => service.IdentifyAsync(id, Cancel))).Code);
        Assert.Empty(Simulator.Devices.Single(d => d.Name == "hp").Identifications);
    }

    [Fact]
    public async Task A_device_that_says_late_who_it_is_keeps_its_place_in_the_search()
    {
        var hp = await AskAsync("hp");
        var late = new LateSource(hp with { Uuid = null, SerialNumber = null }, hp);
        _announced = [late];
        var service = Open();
        service.Search.Start(isWide: false);
        await UntilAsync(() => service.Search.Progress.Found.Count == 1);
        var first = service.Search.Progress.Found[0].Id;
        late.Continue.SetResult();
        await UntilAsync(() => !service.Search.Progress.IsRunning);
        Assert.Equal(first, Assert.Single(service.Search.Progress.Found).Id);
        Assert.Equal(hp.Uuid, service.Search.Find(first)?.Uuid);
    }

    [Fact]
    public async Task A_search_tells_what_is_already_kept()
    {
        _announced = [new FakeSource(await AskAsync("hp"), await AskAsync("scanner"))];
        var service = Open();
        service.Search.Start(isWide: false);
        await UntilAsync(() => !service.Search.Progress.IsRunning);
        Assert.Equal(2, service.Search.Progress.Found.Count);
        Assert.All(service.Search.Progress.Found, f => Assert.False(f.IsKept));

        var printer = service.Search.Progress.Found.Single(f => f.CanPrint);
        var id = await service.AddFoundAsync(printer.Id, Cancel);
        Assert.Equal([printer.Id], service.Search.Progress.Found.Where(f => f.IsKept).Select(f => f.Id));
        service.Remove(id);
        Assert.All(service.Search.Progress.Found, f => Assert.False(f.IsKept));
    }

    [Fact]
    public async Task A_removed_printer_is_gone_with_its_picture()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.PictureUrl is not null);
        service.Remove(id);
        Assert.Equal((0, null), (service.Current.Printers.Count, service.Current.SelectedId));
        Assert.Empty(Directory.EnumerateFiles(_folder["pictures"]));
        Assert.Equal(BridgeErrorCodes.PrinterGone, Assert.Throws<BridgeException>(() => service.Select(id)).Code);
    }

    [Fact]
    public async Task A_printer_rings_only_when_it_knows_how()
    {
        var service = Open();
        var hp = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Abilities.Contains(PrinterAbility.Identify));
        await service.IdentifyAsync(hp, Cancel);
        Assert.Single(Simulator.Devices.Single(d => d.Name == "hp").Identifications);

        var scanner = await service.AddAtAsync(AddressOf("scanner"), Cancel);
        Assert.Equal(BridgeErrorCodes.CannotIdentify, (await Assert.ThrowsAsync<BridgeException>(() => service.IdentifyAsync(scanner, Cancel))).Code);
    }

    [Fact]
    public async Task A_printer_that_waits_for_a_yes_goes_on_from_here()
    {
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = Open(note: notes.Enqueue);
        var device = Simulator.Devices.Single(d => d.Name == "hp");
        await device.ChangeAsync(Scenario.InkLow);
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await service.RefreshAsync(id, Cancel);
        var cause = service.Current.Printers.Single().Health.Causes.Single(c => c.Kind == HealthCauseKind.SupplyToConfirm);
        Assert.True(cause.CanContinue);

        await Task.WhenAll(service.ContinueAsync(id, Cancel), service.ContinueAsync(id, Cancel));

        Assert.Equal(Scenario.InkConfirmed, device.Scenario);
        Assert.Equal(HealthState.Ready, service.Current.Printers.Single().Health.State);
        Assert.Equal(["Printer write: continue with the cartridge CMY: sending", "Printer write: continue with the cartridge CMY: answered 200", "Printer write: continue with the cartridge CMY: Done"], notes);
        // Two presses at once are one action, and it is still known at the next start.
        foreach (var one in new[] { service, Open() })
        {
            var sent = Assert.Single(one.ReadSent(id).Actions);
            Assert.Equal((SentActionKind.ContinueWithCartridge, SentResult.Accepted, 3), (sent.Kind, sent.Result, sent.Colors.Count));
        }
    }

    [Fact]
    public async Task Nothing_is_sent_to_a_printer_that_waits_for_nothing()
    {
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = Open(note: notes.Enqueue);
        await service.ContinueAsync(await service.AddAtAsync(AddressOf("hp"), Cancel), Cancel);
        var other = await service.AddAtAsync(AddressOf("printer"), Cancel);
        await service.ContinueAsync(other, Cancel);
        // Another brand says that its ink is low too, and offers nothing.
        await Simulator.Devices.Single(d => d.Name == "printer").ChangeAsync(Scenario.InkLow);
        await service.RefreshAsync(other, Cancel);
        Assert.DoesNotContain(service.Current.Printers.Single(p => p.Id == other).Health.Causes, c => c.CanContinue);
        Assert.Empty(notes);
        Assert.All(service.Current.Printers, p => Assert.Empty(service.ReadSent(p.Id).Actions));
    }

    [Fact]
    public async Task A_printer_that_went_silent_is_not_said_to_go_on()
    {
        var service = Open();
        var device = Simulator.Devices.Single(d => d.Name == "hp");
        await device.ChangeAsync(Scenario.InkLow);
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await device.ChangeAsync(Scenario.Offline);
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => service.ContinueAsync(id, Cancel))).Code);
    }

    [Fact]
    public async Task The_delay_before_sleep_is_changed_checked_and_put_back()
    {
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = Open(note: notes.Enqueue);
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        Assert.Equal(5, await SleepAsync());

        Assert.Equal(new(SettingChangeResult.Changed, 5, 10), await service.SetSleepAsync(id, 10, Cancel));
        Assert.Equal(10, await SleepAsync());
        // Already there: nothing more is sent.
        Assert.Equal(new(SettingChangeResult.Changed, 10, 10), await service.SetSleepAsync(id, 10, Cancel));
        // Two at once are sent one after the other.
        var both = await Task.WhenAll(service.SetSleepAsync(id, 15, Cancel), service.SetSleepAsync(id, 5, Cancel));
        Assert.All(both, c => Assert.Equal(SettingChangeResult.Changed, c.Result));
        Assert.Contains((both[0].Before, both[1].Before), new (int?, int?)[] { (10, 15), (5, 10) });
        // Never one that the printer does not allow.
        var now = await SleepAsync();
        Assert.Equal(new(SettingChangeResult.NotOffered, now, now), await service.SetSleepAsync(id, 30, Cancel));

        Assert.Equal(3, notes.Count(n => n.EndsWith(": sending", StringComparison.Ordinal)));
        var sent = Open().ReadSent(id).Actions;
        Assert.Equal([5, 10, 15], sent.Select(a => a.Minutes ?? 0).Order());
        Assert.All(sent, a => Assert.Equal((SentActionKind.Sleep, SentResult.Accepted, 0), (a.Kind, a.Result, a.Colors.Count)));

        async Task<int?> SleepAsync() => (await service.ReadSettingsAsync(id, Cancel)).Items.Single(i => i.Kind == PrinterSettingKind.Sleep).Minutes;
    }

    [Fact]
    public async Task The_language_is_changed_checked_and_put_back()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        var first = await LanguageAsync();
        Assert.Equal("en", first.Text);
        Assert.Equal(15, first.LanguageChoices.Count);

        Assert.Equal(new(SettingChangeResult.Changed, "en", "fr"), await service.SetScreenLanguageAsync(id, "fr", Cancel));
        Assert.Equal("fr", (await LanguageAsync()).Text);
        Assert.Equal(new(SettingChangeResult.Changed, "fr", "en"), await service.SetScreenLanguageAsync(id, "en", Cancel));
        // Neither one that it does not have, nor what is not a language at all.
        Assert.Equal(SettingChangeResult.NotOffered, (await service.SetScreenLanguageAsync(id, "pl", Cancel)).Result);
        Assert.Equal(SettingChangeResult.NotOffered, (await service.SetScreenLanguageAsync(id, "<fr>", Cancel)).Result);
        Assert.Equal("en", (await LanguageAsync()).Text);

        var sent = Open().ReadSent(id).Actions;
        Assert.Equal(["en", "fr"], sent.Select(a => a.Language ?? "").Order());
        Assert.All(sent, a => Assert.Equal((SentActionKind.ScreenLanguage, SentResult.Accepted, null), (a.Kind, a.Result, a.Sound)));

        async Task<PrinterSetting> LanguageAsync() => (await service.ReadSettingsAsync(id, Cancel)).Items.Single(i => i.Kind == PrinterSettingKind.ScreenLanguage);
    }

    [Fact]
    public async Task The_sound_of_the_keys_is_changed_checked_and_put_back()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        var first = await SoundAsync();
        Assert.Equal(KeySoundLevel.Soft, first.Sound);
        Assert.Equal([KeySoundLevel.Off, KeySoundLevel.Soft, KeySoundLevel.Medium, KeySoundLevel.Loud], first.SoundChoices);

        Assert.Equal(new(SettingChangeResult.Changed, KeySoundLevel.Soft, KeySoundLevel.Medium), await service.SetKeySoundAsync(id, KeySoundLevel.Medium, Cancel));
        Assert.Equal(KeySoundLevel.Medium, (await SoundAsync()).Sound);
        // Both are on the same page: whichever goes first, neither undoes the other.
        var delay = service.SetSleepAsync(id, 10, Cancel);
        Assert.Equal(SettingChangeResult.Changed, (await service.SetKeySoundAsync(id, KeySoundLevel.Soft, Cancel)).Result);
        Assert.Equal(SettingChangeResult.Changed, (await delay).Result);
        Assert.Equal(KeySoundLevel.Soft, (await SoundAsync()).Sound);
        Assert.Equal(10, (await service.ReadSettingsAsync(id, Cancel)).Items.Single(i => i.Kind == PrinterSettingKind.Sleep).Minutes);

        var sent = Open().ReadSent(id).Actions.Where(a => a.Kind == SentActionKind.KeySound).ToList();
        Assert.Equal([KeySoundLevel.Soft, KeySoundLevel.Medium], sent.Select(a => a.Sound ?? KeySoundLevel.Off).Order());
        Assert.All(sent, a => Assert.Equal((SentResult.Accepted, null), (a.Result, a.Minutes)));

        async Task<PrinterSetting> SoundAsync() => (await service.ReadSettingsAsync(id, Cancel)).Items.Single(i => i.Kind == PrinterSettingKind.KeySound);
    }

    [Fact]
    public async Task The_delay_of_a_printer_where_it_was_never_checked_is_left_alone()
    {
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = Open(note: notes.Enqueue);
        var id = await service.AddAtAsync(AddressOf("printer"), Cancel);
        Assert.Equal(new(SettingChangeResult.NotOffered, null, null), await service.SetSleepAsync(id, 10, Cancel));
        Assert.Equal(new(SettingChangeResult.NotOffered, null, null), await service.SetKeySoundAsync(id, KeySoundLevel.Off, Cancel));
        Assert.Equal(new(SettingChangeResult.NotOffered, null, null), await service.SetScreenLanguageAsync(id, "fr", Cancel));
        Assert.Empty(notes);
        Assert.Empty(service.ReadSent(id).Actions);

        var hp = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await Simulator.Devices.Single(d => d.Name == "hp").ChangeAsync(Scenario.Offline);
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => service.SetSleepAsync(hp, 10, Cancel))).Code);
        Assert.Empty(notes);
    }

    [Fact]
    public async Task The_reference_of_a_low_cartridge_is_read_from_the_printer()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.PictureUrl is not null && c.Abilities.Contains(PrinterAbility.TwoSided));
        await service.RefreshAsync(id, Cancel);
        var low = service.Current.Printers.Single().Health.Supplies.Where(ReferenceFinder.IsToReplace).ToList();
        Assert.NotEmpty(low);
        var read = await service.ReadSupplyReferencesAsync(id, Cancel);
        Assert.True(read.HasAnswered);
        Assert.Equal(low.Select(s => (s.Name, (string?)"HP 62")), read.ToBuy.Select(b => (b.Supply.Name, b.Reference)));
    }

    [Fact]
    public async Task What_to_buy_is_told_for_every_cartridge_and_a_removed_printer_takes_its_notes_along()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Health.Supplies.Count > 0);
        var guide = await service.ReadBuyingGuideAsync(id, Cancel);
        Assert.True(guide.HasAnswered);
        Assert.Equal(["HP 62", "HP 62"], guide.Cartridges.Select(c => c.Reference));
        Assert.All(guide.Cartridges, c => Assert.Null(c.NotedAt));

        service.NoteReferences(id, [new(guide.Cartridges[0].Key, "HP 62XL")]);
        var file = _folder["cartridge-references.json"];
        Assert.Contains("HP 62XL", await File.ReadAllTextAsync(file, Cancel), StringComparison.Ordinal);
        service.Remove(id);
        Assert.DoesNotContain("HP 62XL", await File.ReadAllTextAsync(file, Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refilled_cartridge_is_followed_until_told_otherwise()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Health.Supplies.Count > 0);
        var guide = await service.ReadRefillsAsync(id, Cancel);
        Assert.True(guide.CanCount);
        Assert.All(guide.Cartridges, c => Assert.Null(c.Estimate));

        var key = guide.Cartridges[0].Key;
        await service.NoteRefillAsync(new(id, key, IsRefilled: true), Cancel);
        Assert.Equal(0, (await service.ReadRefillsAsync(id, Cancel)).Cartridges[0].Estimate?.PagesSince);
        Assert.Empty((await service.ReadEndingRefillsAsync(id, Cancel)).Cartridges);
        await service.NoteRefillAsync(new(id, key, IsRefilled: false), Cancel);
        Assert.Null((await service.ReadRefillsAsync(id, Cancel)).Cartridges[0].Estimate);

        await service.NoteRefillAsync(new(id, key, IsRefilled: true), Cancel);
        service.Remove(id);
        Assert.DoesNotContain(id, await File.ReadAllTextAsync(_folder["refilled-cartridges.json"], Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_price_that_was_given_is_told_to_every_screen()
    {
        var service = Open();
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await UntilAsync(service, c => c.Health.Supplies.Count > 0);
        var cartridge = service.ReadPageCosts(id).Cartridges[0].Cartridge;
        List<Guid> told = [];
        service.PageCostsChanged += told.Add;
        Assert.Equal(20, service.SetCartridgePrice(id, cartridge, 20).Cartridges[0].Price?.Amount);
        Assert.Contains(Guid.Parse(id), told);
    }

    [Fact]
    public async Task The_settings_of_the_printer_are_read_as_long_as_it_answers()
    {
        var service = Open(new SetClock());
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        var settings = await service.ReadSettingsAsync(id, Cancel);
        Assert.True(settings.IsComplete);
        var paper = settings.Items.Single(s => s.Kind == PrinterSettingKind.DefaultPaper);
        Assert.Equal((new PaperSize("na_letter_8.5x11in", 215.9, 279.4), null), (paper.Paper, paper.Text));
        Assert.Equal(KeySoundLevel.Soft, settings.Items.Single(s => s.Kind == PrinterSettingKind.KeySound).Sound);

        await Simulator.Devices.Single(d => d.Name == "hp").ChangeAsync(Scenario.Offline);
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => service.ReadSettingsAsync(id, Cancel))).Code);
    }

    [Fact]
    public async Task A_long_pause_is_told_and_the_ink_is_remembered_when_the_printer_is_off()
    {
        var clock = new SetClock();
        var service = Open(clock);
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await service.RefreshAsync(id, Cancel);
        await UntilAsync(() => File.Exists(_folder["printing-pauses.json"]));
        Assert.Null(service.Current.Printers.Single().Pause);
        await service.ReadInkUseAsync(id, Cancel);
        Assert.Equivalent(new InkOfPrints(true, false, 0, []), service.ReadInkOfPrints(id));

        clock.Now += TimeSpan.FromDays(31);
        // The end of the first reading comes a moment after its file.
        await UntilAsync(() =>
        {
            // Past the wait between two readings.
            clock.Now += TimeSpan.FromHours(1);
            service.RefreshAsync(id, Cancel).Wait(Cancel);
            return service.Current.Printers.Single().Pause is not null;
        });
        Assert.False(service.Current.Printers.Single().Pause?.IsRead);
        Assert.InRange(service.Current.Printers.Single().Pause!.Days, 31, 40);
        service.MarkPauseRead(id);
        Assert.True(service.Current.Printers.Single().Pause?.IsRead);
        service.Dispose();

        await Simulator.Devices.Single(d => d.Name == "hp").ChangeAsync(Scenario.Offline);
        var next = Open(clock);
        await next.RefreshAsync(id, Cancel);
        var card = next.Current.Printers.Single();
        Assert.Equal((HealthState.Unreachable, true, null), (card.Health.State, card.HasInk, card.Pause));
        Assert.Equal(BridgeErrorCodes.NoAnswer, (await Assert.ThrowsAsync<BridgeException>(() => next.ReadInkUseAsync(id, Cancel))).Code);
    }

    [Fact]
    public async Task Printers_that_cannot_be_read_do_not_lose_their_pauses()
    {
        var clock = new SetClock();
        var service = Open(clock);
        var id = await service.AddAtAsync(AddressOf("hp"), Cancel);
        await service.RefreshAsync(id, Cancel);
        await UntilAsync(() => File.Exists(_folder["printing-pauses.json"]));
        service.Dispose();

        using (File.Open(_folder[PrinterRegistry.FileName], FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Open(clock).Dispose();
        Assert.Contains(id.ToString(), File.ReadAllText(_folder["printing-pauses.json"]));
    }

    private string AddressOf(string name) => $"127.0.0.1:{Simulator.Devices.Single(d => d.Name == name).Port}";

    private PrintersService Open(TimeProvider? clock = null, Action<string>? note = null)
    {
        var network = new DeviceNetwork(address => _probe(address), () => _announced, () => []);
        var service = new PrintersService(new DataFolder(_folder.Root), _content, network, _ => { }, clock, note);
        _open.Add(service);
        return service;
    }

    private async Task<DiscoveredDevice> AskAsync(string name)
    {
        var address = Simulator.Devices.Single(d => d.Name == name).Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, _) => { }).RunAsync(Cancel)) found = devices;
        return Assert.Single(found);
    }

    private static async Task<FoundPrinter> FoundAsync(PrintersService service)
    {
        await UntilAsync(() => !service.Search.Progress.IsRunning);
        return Assert.Single(service.Search.Progress.Found);
    }

    private static async Task<PrinterCard> UntilAsync(PrintersService service, Func<PrinterCard, bool> isReady)
    {
        await UntilAsync(() => service.Current.Printers.Any(isReady));
        return service.Current.Printers.First(isReady);
    }

    private static async Task UntilAsync(Func<bool> isTrue)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(20));
        while (!isTrue()) await Task.Delay(20, patience.Token);
    }

    /// <summary>Tells a second thing once it is allowed to.</summary>
    private sealed class LateSource(DiscoveredDevice first, DiscoveredDevice then) : IDiscoverySource
    {
        public TaskCompletionSource Continue { get; } = new();

        public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var sighting in new FakeSource(first).FindAsync(cancellationToken)) yield return sighting;
            await Continue.Task.WaitAsync(cancellationToken);
            await foreach (var sighting in new FakeSource(then).FindAsync(cancellationToken)) yield return sighting;
        }
    }
}
