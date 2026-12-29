using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.App.Tests;

public sealed class ScanServiceTests : ScanTest
{
    [Fact]
    public async Task Offers_what_the_scanner_can_do()
    {
        var offer = await Scanning.OfferAsync(await AddPrinterAsync("scanner"), Cancel);

        Assert.Contains(offer.Sources, s => s.Source == ScanSourceChoice.Glass);
        Assert.Contains(offer.Sources, s => s.Source == ScanSourceChoice.Feeder);
        Assert.All(offer.Sources, s => Assert.Equal([75, 150, 300, 600], s.Resolutions));
        Assert.Equal(300, offer.Defaults.Resolution);
        Assert.Null(offer.Defaults.Source);
    }

    [Fact]
    public async Task Says_when_the_printer_has_no_scanner()
    {
        var printer = await AddPrinterAsync("printer");

        var refusal = await Assert.ThrowsAsync<BridgeException>(() => Scanning.OfferAsync(printer, Cancel));

        Assert.Equal(BridgeErrorCodes.NoScanner, refusal.Code);
    }

    [Fact]
    public async Task Takes_every_sheet_of_the_feeder_when_it_holds_some()
    {
        var printer = await AddPrinterAsync("scanner");
        await Scanning.OfferAsync(printer, Cancel);
        Assert.Equal(FeederContent.Loaded, (await Scanning.FeederAsync(printer, Cancel)).Content);

        var run = await ScanAsync(printer);

        Assert.Equal((ScanStage.Done, ScanSourceChoice.Feeder, 3), (run.Stage, run.Source, run.PagesRead));
        Assert.Equal(3, DocumentOn().Pages.Count);
        Assert.Equal("Scan of today", DocumentOn().Name);
        Assert.False(DocumentOn().IsSaved);
        Assert.Empty(Reported);
    }

    [Fact]
    public async Task Says_that_the_sheets_were_not_caught_when_only_the_printer_itself_knows()
    {
        var printer = await AddPrinterAsync("hp");
        await ChangeAsync("hp", "feeder-misfeed");

        var run = await ScanAsync(printer);

        Assert.Equal((ScanStage.Failed, ScanSourceChoice.Feeder, ScanProblem.FeederMisfeed, 0), (run.Stage, run.Source, run.Problem, run.PagesRead));
        Assert.Empty(Reported);
    }

    [Fact]
    public async Task Tells_that_the_feeder_did_not_catch_the_sheets_for_any_brand()
    {
        using var device = SimulatedDevice.GenericAllInOne(0, Fast);
        await device.StartAsync(Scenario.FeederMisfeed);
        var printer = await Printers.AddAtAsync($"{device.Address.Host}:{device.Port}", Cancel);

        var run = await ScanAsync(printer);

        Assert.Equal((ScanStage.Failed, ScanSourceChoice.Feeder, ScanProblem.FeederMisfeed, 0), (run.Stage, run.Source, run.Problem, run.PagesRead));
        Assert.Empty(Reported);
    }

    [Fact]
    public async Task Remembers_from_one_start_to_the_next_that_the_feeder_fails_again()
    {
        using var device = SimulatedDevice.GenericAllInOne(0, Fast);
        await device.StartAsync(Scenario.FeederMisfeed);
        var printer = await Printers.AddAtAsync($"{device.Address.Host}:{device.Port}", Cancel);
        Assert.Equal(1, (await ScanAsync(printer)).FeederIncidents);
        Assert.Equal(0, (await ScanAsync(printer, source: ScanSourceChoice.Glass)).FeederIncidents);

        using var next = StartScanning(new SetClock { Now = DateTimeOffset.UtcNow.AddHours(1) });
        await next.StartAsync(new(PageDesk.Scan, printer, Usual with { Source = ScanSourceChoice.Feeder }, "Scan of today"), Cancel);
        await UntilAsync(() => next.Current.Runs is [{ Stage: ScanStage.Failed }]);

        Assert.Equal(2, next.Current.Runs[0].FeederIncidents);
        Assert.Empty(Reported);
    }

    [Fact]
    public async Task Uses_the_glass_when_the_feeder_is_empty_and_adds_to_the_same_document()
    {
        var printer = await AddPrinterAsync("hp");

        Assert.Equal(ScanSourceChoice.Glass, (await ScanAsync(printer)).Source);
        var first = DocumentOn();
        await ScanAsync(printer);

        Assert.Equal(first.Id, DocumentOn().Id);
        Assert.Equal(2, DocumentOn().Pages.Count);
        Assert.Equal(first.Pages[0].Id, DocumentOn().Pages[0].Id);
    }

    [Fact]
    public async Task Shows_each_page_as_soon_as_it_comes()
    {
        await ScanAsync(await AddPrinterAsync("scanner"));

        var counts = Shown.Select(s => s.Document?.Pages.Count ?? 0).Distinct();
        Assert.Equal([1, 2, 3], counts);
        Assert.Contains(Told, r => r is { Stage: ScanStage.Scanning, PagesRead: 1 });
    }

    [Fact]
    public async Task Keeps_the_pages_that_came_before_a_jam()
    {
        var printer = await AddPrinterAsync("scanner");
        await StartAsync(printer);
        await UntilAsync(() => RunOn() is { PagesRead: > 0 });
        await ChangeAsync("scanner", "jam");

        var run = await EndAsync();

        Assert.Equal((ScanStage.Failed, ScanProblem.FeederJam), (run.Stage, run.Problem));
        Assert.Equal(run.PagesRead, DocumentOn().Pages.Count);
    }

    [Fact]
    public async Task Says_what_blocks_a_scan_that_cannot_start()
    {
        var printer = await AddPrinterAsync("scanner");
        await ChangeAsync("scanner", "busy");

        Assert.Equal(ScanProblem.Busy, (await ScanAsync(printer, source: ScanSourceChoice.Glass)).Problem);
        Assert.Null(Work.Of(PageDesk.Scan).State.Document);
    }

    [Fact]
    public async Task Stops_when_asked_and_keeps_what_came()
    {
        var printer = await AddPrinterAsync("scanner");
        await StartAsync(printer);
        await UntilAsync(() => RunOn() is { PagesRead: > 0 });

        Scanning.Stop();
        var run = await EndAsync();

        Assert.Equal(ScanStage.Stopped, run.Stage);
        Assert.Equal(run.PagesRead, DocumentOn().Pages.Count);
        Scanning.Dismiss(PageDesk.Scan);
        Assert.Null(RunOn());
    }

    [Fact]
    public async Task Is_stopped_even_when_asked_during_the_last_page()
    {
        var printer = await AddPrinterAsync("scanner");
        Scanning.Changed += activity =>
        {
            if (activity.Runs is [{ Stage: ScanStage.Scanning, PagesRead: 1 }]) Scanning.Stop();
        };

        var run = await ScanAsync(printer, source: ScanSourceChoice.Glass);

        Assert.Equal(ScanStage.Stopped, run.Stage);
        Assert.Single(DocumentOn().Pages);
    }

    [Fact]
    public async Task Does_one_scan_at_a_time_and_guards_its_pages_meanwhile()
    {
        var printer = await AddPrinterAsync("scanner");
        await StartAsync(printer);

        Assert.Equal(BridgeErrorCodes.AlreadyScanning, (await Assert.ThrowsAsync<BridgeException>(() => StartAsync(printer, PageDesk.Copy))).Code);
        Assert.Equal(BridgeErrorCodes.AlreadyScanning, Assert.Throws<BridgeException>(() => Work.Close(PageDesk.Scan)).Code);

        await EndAsync();
        Work.Close(PageDesk.Scan);
        Assert.Null(Work.Of(PageDesk.Scan).State.Document);
    }

    [Fact]
    public async Task Remembers_how_the_scan_of_each_desk_ended()
    {
        var printer = await AddPrinterAsync("scanner");
        await StartAsync(printer, PageDesk.Copy);
        await UntilAsync(() => RunOn(PageDesk.Copy) is { PagesRead: > 0 });
        Scanning.Stop();
        await EndAsync(PageDesk.Copy);

        await ScanAsync(printer, source: ScanSourceChoice.Glass);

        Assert.Equal(ScanStage.Stopped, RunOn(PageDesk.Copy)!.Stage);
        Scanning.Dismiss(PageDesk.Scan);
        Assert.Null(RunOn());
        Assert.NotNull(RunOn(PageDesk.Copy));
    }

    [Fact]
    public async Task Leaves_a_photocopy_as_its_original_and_away_from_the_scan()
    {
        await ScanAsync(await AddPrinterAsync("scanner"), PageDesk.Copy);

        Assert.Null(Work.Of(PageDesk.Scan).State.Document);
        Assert.All(DocumentOn(PageDesk.Copy).Pages, p => Assert.Null(p.Original));
        Assert.Equal(PageEdit.Add, DocumentOn(PageDesk.Copy).Undo);
        var toPrint = Work.ToPrint(PageDesk.Copy, Cancel);
        Assert.Equal(3, toPrint.PageCount);
    }
}
