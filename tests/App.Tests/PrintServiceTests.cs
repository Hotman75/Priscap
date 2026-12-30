using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Tests;

public sealed class PrintServiceTests : PrintTest
{
    [Fact]
    public async Task A_printer_that_refuses_new_documents_says_so_in_its_own_words()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer);
        await ChangeAsync("printer", "busy");

        // It accepts the settings and only refuses the document itself.
        Assert.True((await Printing.StartAsync(new(request, false), Cancel)).IsStarted);
        var end = await EndAsync();
        Assert.Equal((PrintStage.Failed, PrintFailure.Busy, 0), (end.Stage, end.Failure, end.Printed));
    }

    [Fact]
    public async Task The_offer_follows_the_printer()
    {
        var simple = await Printing.OfferAsync(await AddPrinterAsync("printer"), Cancel);
        var hp = await Printing.OfferAsync(await AddPrinterAsync("hp"), Cancel);

        Assert.Equal(["main"], simple.Trays);
        Assert.Contains(simple.Papers, p => p is { Id: "iso_a4_210x297mm", Width: 210, Height: 297 });
        Assert.Equal((3, 99), (simple.Sides.Count, simple.MostCopies));
        Assert.False(simple.CanPrintBorderless);
        Assert.All(simple.Colors, c => Assert.NotEqual(ProofLevel.Measured, c.Proof));

        Assert.Equal(["main", "photo"], hp.Trays);
        Assert.True(hp.CanPrintBorderless);
        Assert.Equal(Enum.GetValues<ColorChoice>(), hp.Colors.Select(c => c.Color).Order());
        Assert.Contains(hp.Papers, p => p.Id == hp.Defaults.Paper);
    }

    [Fact]
    public async Task A_print_is_followed_to_its_last_page()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Copies = 2 });
        Assert.True((await Printing.StartAsync(new(request, false), Cancel)).IsStarted);
        var end = await EndAsync();

        Assert.Equal((PrintStage.Completed, 8, 8, "Pages.pdf"), (end.Stage, end.Printed, end.ToPrint, end.DocumentName));
        Assert.Equal(PrintStage.Sending, Told[0]!.Stage);
        Assert.Equal(end, Told[^1]);
        Assert.Single(Told.Select(r => r!.Id).Distinct());
        Assert.Empty(Reported);

        Printing.Dismiss();
        Assert.Null(Printing.Current.Run);
    }

    [Fact]
    public async Task The_ink_counters_are_kept_around_a_print()
    {
        var ledger = Path.Combine(DataPath, "ink-ledger.json");
        var printer = await AddPrinterAsync("hp");
        await UntilAsync(() => Printers.Find(printer) is { HasInk: true });
        Assert.False(File.Exists(ledger));
        Assert.True((await Printing.StartAsync(new(await RequestAsync((await OpenPagesAsync()).Id, printer), true), Cancel)).IsStarted);
        await EndAsync();
        await UntilAsync(() => File.Exists(ledger) && File.ReadAllText(ledger).Contains("rintedAt\": \"2", StringComparison.Ordinal));
        Assert.Empty(Reported);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_print_canceled_on_the_way_is_noted_even_when_the_app_closes(bool closes)
    {
        var ledger = Path.Combine(DataPath, "ink-ledger.json");
        var printer = await AddPrinterAsync("hp");
        await UntilAsync(() => Printers.Find(printer) is { HasInk: true });
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Copies = 8 });
        Assert.True((await Printing.StartAsync(new(request, true), Cancel)).IsStarted);
        await UntilAsync(() => Printing.Current.Run is { Printed: > 0 });
        Printing.Cancel();
        await UntilAsync(() => Printing.Current.Run is { Stage: >= PrintStage.Canceling });
        if (closes)
        {
            Printing.Dispose();
            Printers.Dispose();
        }
        Assert.Equal(PrintStage.Canceled, (await EndAsync()).Stage);
        await UntilAsync(() => File.ReadAllText(ledger).Contains("nterruptedAt\": \"2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_obstacle_is_told_first_and_the_user_may_go_on()
    {
        var printer = await AddPrinterAsync("printer");
        await ChangeAsync("printer", "tray-empty");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer);

        var answer = await Printing.StartAsync(new(request, false), Cancel);
        Assert.False(answer.IsStarted);
        Assert.NotNull(answer.Obstacles);
        Assert.Null(Printing.Current.Run);
        Assert.Empty(Device("printer").Printed!.Documents);

        Assert.True((await Printing.StartAsync(new(request, true), Cancel)).IsStarted);
        await UntilAsync(() => Printing.Current.Run is { Stage: PrintStage.Stopped or PrintStage.Waiting, Cause: not null });
        await ChangeAsync("printer", "normal");
        Assert.Equal(PrintStage.Completed, (await EndAsync()).Stage);
    }

    [Fact]
    public async Task Only_one_print_runs_at_a_time_and_it_can_be_cancelled()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Copies = 90 });
        await Printing.StartAsync(new(request, false), Cancel);

        var second = await Assert.ThrowsAsync<BridgeException>(() => Printing.StartAsync(new(request, false), Cancel));
        Assert.Equal(BridgeErrorCodes.AlreadyPrinting, second.Code);
        Printing.Dismiss();
        Assert.NotNull(Printing.Current.Run);

        Printing.Cancel();
        var end = await EndAsync();
        Assert.Equal(PrintStage.Canceled, end.Stage);
        Assert.InRange(end.Printed, 0, 359);

        Assert.True((await Printing.StartAsync(new(request with { Choices = request.Choices with { Copies = 1 } }, false), Cancel)).IsStarted);
        Assert.Equal(PrintStage.Completed, (await EndAsync()).Stage);
    }

    [Fact]
    public async Task The_document_may_be_closed_while_it_prints()
    {
        var printer = await AddPrinterAsync("printer");
        var document = await OpenPagesAsync();
        var request = await RequestAsync(document.Id, printer, c => c with { Copies = 5 });
        await Printing.StartAsync(new(request, false), Cancel);
        Documents.Close(document.Id);

        Assert.Equal((PrintStage.Completed, 20), ((await EndAsync()).Stage, Printing.Current.Run!.Printed));
        var gone = await Assert.ThrowsAsync<BridgeException>(() => Printing.StartAsync(new(request, false), Cancel));
        Assert.Equal(BridgeErrorCodes.DocumentGone, gone.Code);
    }

    [Fact]
    public async Task A_printer_that_is_off_is_told_before_printing()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer);
        await ChangeAsync("printer", "offline");

        var error = await Assert.ThrowsAsync<BridgeException>(() => Printing.StartAsync(new(request, false), Cancel));
        Assert.Equal(BridgeErrorCodes.NoAnswer, error.Code);
        Assert.Null(Printing.Current.Run);
    }

    [Fact]
    public async Task Closing_the_app_stops_what_is_being_sent_without_waiting_long()
    {
        var printer = await AddPrinterAsync("printer");
        await Printing.StartAsync(new(await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Copies = 90 }), false), Cancel);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Printing.Dispose();
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
    }

    [Fact]
    public async Task Closing_the_app_lets_the_printer_finish_what_it_has_in_full()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer);
        await Printing.StartAsync(new(request, false), Cancel);
        await UntilAsync(() => Printing.Current.Run is { } run && run.Sent >= run.ToSend && run.ToSend > 0);

        Printing.Dispose();
        Assert.True(Printing.Current.Run!.IsHandedOver);
        Assert.Equal(PrintStage.Completed, (await EndAsync()).Stage);
    }

    [Fact]
    public async Task A_choice_that_was_not_offered_is_refused()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Tray = "cellar" });

        var error = await Assert.ThrowsAsync<BridgeException>(() => Printing.StartAsync(new(request, false), Cancel));
        Assert.Equal(BridgeErrorCodes.InvalidRequest, error.Code);
    }
}
