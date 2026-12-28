using PrinterApp.Documents;
using PrinterApp.Ipp;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Tests;

/// <summary>The life of a job: what goes wrong, and what the user is told.</summary>
public sealed class JobTests : PrintingTest
{
    private static readonly PrintSettings Gray = new() { Color = PrintColor.BlackAndWhite };

    [Fact]
    public async Task Progress_never_goes_back_and_ends_complete()
    {
        using var document = new ColoredDocument(5);
        await PrintAsync("printer", document, await RecipeAsync("printer", Gray));
        Assert.Equal((PrintPhase.Sending, 0, 5, 0, 5), Tuple(Progress[0]));
        Assert.Equal((5, 5), (Progress[^1].Sent, Progress[^1].Printed));
        Assert.Contains(Progress, p => p.Phase == PrintPhase.Printing);
        Assert.Equal(Progress.Select(p => p.Printed).Order(), Progress.Select(p => p.Printed));
        Assert.Equal(Progress.Select(p => p.Sent).Order(), Progress.Select(p => p.Sent));
    }

    [Theory]
    [InlineData("tray-empty")]
    [InlineData("jam")]
    public async Task A_printer_that_stopped_is_told_then_the_print_goes_on(string scenario)
    {
        using var document = new ColoredDocument(2);
        var recipe = await RecipeAsync("printer", Gray);
        await ChangeAsync("printer", scenario);
        var printing = PrintAsync("printer", document, recipe);
        await UntilAsync(() => Progress.Any(p => p.Reasons.Contains("printer-stopped")));
        Assert.False(printing.IsCompleted);
        await ChangeAsync("printer", "normal");
        Assert.Equal(PrintResult.Completed, (await printing).Result);
    }

    [Fact]
    public async Task A_busy_printer_refuses_and_nothing_is_drawn()
    {
        var drawn = 0;
        using var document = new ColoredDocument(1) { Drawing = _ => drawn++ };
        var recipe = await RecipeAsync("printer", Gray);
        await ChangeAsync("printer", "busy");
        var ex = await Assert.ThrowsAsync<PrintException>(() => PrintAsync("printer", document, recipe));
        Assert.Contains(ex.Error, new[] { PrintError.Busy, PrintError.NotAccepting });
        Assert.Equal(0, drawn);
    }

    [Fact]
    public async Task A_printer_that_is_off_is_unreachable()
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", Gray);
        await ChangeAsync("printer", "offline");
        Assert.Equal(PrintError.Unreachable, (await Assert.ThrowsAsync<PrintException>(() => PrintAsync("printer", document, recipe))).Error);
    }

    [Fact]
    public async Task A_printer_lost_in_the_middle_is_not_said_to_have_printed_nothing()
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", Gray with { Copies = 99 });
        var printing = PrintAsync("printer", document, recipe);
        await UntilAsync(() => Progress.Any(p => p.Printed > 0));
        await ChangeAsync("printer", "offline");
        Assert.Equal(PrintError.ContactLost, (await Assert.ThrowsAsync<PrintException>(() => printing)).Error);
    }

    [Fact]
    public async Task Canceling_stops_the_printer()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var document = new ColoredDocument(1);
        var printing = PrintAsync("printer", document, await RecipeAsync("printer", Gray with { Copies = 99 }), stop.Token);
        await UntilAsync(() => Progress.Any(p => p.Printed > 0));
        await stop.CancelAsync();
        var outcome = await printing;
        Assert.Equal(PrintResult.Canceled, outcome.Result);
        Assert.InRange(outcome.Printed, 1, 98);
        Assert.Contains(Progress, p => p.Phase == PrintPhase.Canceling);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Canceling_while_pages_are_leaving_leaves_no_job_behind(bool opensJobFirst)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var document = new ColoredDocument(500) { Drawing = page => { if (page == 2) stop.Cancel(); } };
        var recipe = await RecipeAsync("printer", Gray) with { OpensJobFirst = opensJobFirst };
        Assert.Equal(PrintResult.Canceled, (await PrintAsync("printer", document, recipe, stop.Token)).Result);
        Assert.Empty(Received("printer"));
        await AssertNoJobAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_page_that_cannot_be_drawn_is_named_and_the_job_is_dropped(bool opensJobFirst)
    {
        using var document = new ColoredDocument(4) { Damaged = 2 };
        var recipe = await RecipeAsync("printer", Gray) with { OpensJobFirst = opensJobFirst };
        var ex = await Assert.ThrowsAsync<DocumentException>(() => PrintAsync("printer", document, recipe));
        Assert.Equal((DocumentError.Damaged, 2), (ex.Error, ex.PageIndex));
        await AssertNoJobAsync();
    }

    [Fact]
    public async Task A_print_can_be_examined_without_printing()
    {
        using var client = Client("printer");
        var sender = new PrintSender(client, Fast);
        var check = await sender.CheckAsync(await RecipeAsync("printer", Gray), Cancel);
        Assert.True(check.WasExamined);
        Assert.Empty(check.Ignored);
        var odd = await sender.CheckAsync(await RecipeAsync("printer", Gray with { Paper = PaperChoice.A4 with { Type = "velvet", Tray = "tray-9" } }), Cancel);
        Assert.Equal([PrintSetting.PaperType, PrintSetting.Tray], odd.Ignored);
        Assert.Empty(Received("printer"));
    }

    [Fact]
    public async Task Settings_that_exclude_each_other_are_named()
    {
        using var client = Client("hp");
        var recipe = await RecipeAsync("hp", new() { Paper = new(10000, 15000, "photographic-glossy"), Sides = Raster.Sides.TwoSidedLongEdge });
        Assert.Contains(PrintSetting.Sides, (await new PrintSender(client, Fast).CheckAsync(recipe, Cancel)).Ignored);
    }

    private async Task AssertNoJobAsync()
    {
        using var client = Client("printer");
        await UntilAsync(() => client.GetJobsAsync("not-completed", cancellationToken: Cancel).GetAwaiter().GetResult() is { Status: IppStatus.Ok } answer && !answer.Jobs.Any());
    }

    private static (PrintPhase, int, int, int, int) Tuple(PrintProgress p) => (p.Phase, p.Sent, p.ToSend, p.Printed, p.ToPrint);

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var end = Environment.TickCount64 + 15_000; !condition(); await Task.Delay(10, Cancel))
            Assert.True(Environment.TickCount64 < end, "It never happened.");
    }
}
