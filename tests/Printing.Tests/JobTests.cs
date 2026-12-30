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
    public async Task A_side_is_not_said_sent_as_soon_as_it_is_drawn()
    {
        var ahead = 0;
        // Each drawing starts before the previous side can have left in full.
        using var document = new ColoredDocument(12) { Drawing = page => ahead = Math.Max(ahead, page - Progress[^1].Sent) };
        await PrintAsync("printer", document, await RecipeAsync("printer", Gray));
        Assert.InRange(ahead, 1, 12);
        Assert.Equal(12, Progress[^1].Sent);
    }

    [Fact]
    public async Task Progress_never_goes_back_and_ends_complete()
    {
        using var document = new ColoredDocument(5);
        await PrintAsync("printer", document, await RecipeAsync("printer", Gray));
        Assert.Equal((PrintPhase.Sending, 0, 5, 0, 5), Tuple(Progress[0]));
        Assert.Equal((5, 5), (Progress[^1].Sent, Progress[^1].Printed));
        Assert.Contains(Progress, p => p.Phase == PrintPhase.Printing);
        // Handed over only once everything has left, and never taken back.
        Assert.All(Progress, p => Assert.True(!p.IsHandedOver || p.Sent == p.ToSend));
        Assert.Equal(Progress.Select(p => p.IsHandedOver).Order(), Progress.Select(p => p.IsHandedOver));
        Assert.True(Progress[^1].IsHandedOver);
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
        await UntilAsync(() => Progress.Any(p => p.Reasons.Contains("printer-stopped")), printing);
        Assert.False(printing.IsCompleted);
        await ChangeAsync("printer", "normal");
        Assert.Equal(PrintResult.Completed, (await printing).Result);
    }

    [Theory]
    [InlineData("tray-empty")]
    [InlineData("jam")]
    public async Task A_stop_that_needs_somebody_is_told_without_patience(string scenario)
    {
        using var document = new ColoredDocument(30);
        var recipe = await RecipeAsync("printer", Gray);
        var printing = PrintAsync("printer", document, recipe, timing: Fast with { BriefStop = TimeSpan.FromMinutes(5) });
        await UntilAsync(() => Progress.Any(p => p.Printed > 0), printing);
        await ChangeAsync("printer", scenario);
        await UntilAsync(() => Progress.Any(p => p.Phase == PrintPhase.Stopped), printing);
        await ChangeAsync("printer", "normal");
        Assert.Equal(PrintResult.Completed, (await printing).Result);
    }

    [Fact]
    public void A_brief_stop_is_not_told_and_a_long_one_is()
    {
        List<PrintProgress> told = [];
        var stopped = new JobReading(6, 1, ["printer-stopped"]);
        var tracker = new ProgressTracker(new Listener(told.Add), 4, 4, 1, TimeSpan.FromMilliseconds(200));
        tracker.Read(new(5, 1, []), isSent: true);
        tracker.Read(stopped, isSent: true);
        tracker.Read(new(5, 2, []), isSent: true);
        Assert.DoesNotContain(told, p => p.Phase == PrintPhase.Stopped || p.Reasons.Count > 0);

        tracker.Read(stopped, isSent: true);
        Assert.Equal((PrintPhase.Printing, 2), (told[^1].Phase, told[^1].Printed));
        Thread.Sleep(250);
        tracker.Read(stopped, isSent: true);
        Assert.Equal(PrintPhase.Stopped, told[^1].Phase);
        Assert.Equal(["printer-stopped"], told[^1].Reasons);
    }

    [Fact]
    public void A_stop_with_a_reason_is_told_at_once()
    {
        List<PrintProgress> told = [];
        var tracker = new ProgressTracker(new Listener(told.Add), 4, 4, 1, TimeSpan.FromMinutes(1));
        tracker.Read(new(6, 0, ["printer-stopped", "resources-are-not-ready"]), isSent: true);
        Assert.Equal(PrintPhase.Stopped, told[^1].Phase);
    }

    [Fact]
    public void A_stop_already_told_stays_told()
    {
        List<PrintProgress> told = [];
        var tracker = new ProgressTracker(new Listener(told.Add), 4, 4, 1, TimeSpan.FromMinutes(1));
        tracker.Read(new(6, 0, ["printer-stopped"]) { Need = StopNeed.Somebody }, isSent: true);
        tracker.Read(new(6, 0, ["printer-stopped"]), isSent: true);
        Assert.Equal(PrintPhase.Stopped, told[^1].Phase);
    }

    [Fact]
    public void A_job_that_runs_while_pages_are_leaving_is_told()
    {
        List<PrintProgress> told = [];
        var tracker = new ProgressTracker(new Listener(told.Add), 4, 4, 1, TimeSpan.Zero);
        tracker.Read(new(5, 0, []), isSent: false);
        Assert.Equal((PrintPhase.Sending, true), (told[^1].Phase, told[^1].IsRunning));
        // Over before it began: no page was on its way.
        tracker.Read(new(7, 0, []), isSent: true);
        Assert.False(told[^1].IsRunning);
    }

    [Theory]
    [InlineData("tray-empty", true)]
    [InlineData("jam", false)]
    public async Task A_stop_for_want_of_paper_is_told_apart(string scenario, bool waitsForPaper)
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", Gray with { Copies = 30 });
        var printing = PrintAsync("printer", document, recipe);
        await UntilAsync(() => Progress.Any(p => p.Printed > 0), printing);
        await ChangeAsync("printer", scenario);
        await UntilAsync(() => Progress.Any(p => p.Phase == PrintPhase.Stopped), printing);
        Assert.Equal(waitsForPaper, Progress.Last(p => p.Phase == PrintPhase.Stopped).WaitsForPaper);
        await ChangeAsync("printer", "normal");
        await printing;
    }

    private sealed class Listener(Action<PrintProgress> tell) : IProgress<PrintProgress>
    {
        public void Report(PrintProgress value) => tell(value);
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
        var printing = PrintAsync("printer", document, recipe, timing: Fast with { LongestSilence = TimeSpan.FromSeconds(2) });
        await UntilAsync(() => Progress.Any(p => p.Printed > 0), printing);
        await ChangeAsync("printer", "offline");
        Assert.Equal(PrintError.ContactLost, (await Assert.ThrowsAsync<PrintException>(() => printing)).Error);
    }

    [Fact]
    public async Task Canceling_stops_the_printer()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var document = new ColoredDocument(1);
        var printing = PrintAsync("printer", document, await RecipeAsync("printer", Gray with { Copies = 99 }), stop.Token);
        await UntilAsync(() => Progress.Any(p => p.Printed > 0), printing);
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
        var recipe = await RecipeAsync("hp", new() { Paper = new(10000, 15000, "photographic-glossy") });
        // A recipe avoids this by itself: here the question is what the printer answers.
        recipe = recipe with { Settings = recipe.Settings with { Sides = Raster.Sides.TwoSidedLongEdge } };
        Assert.Contains(PrintSetting.Sides, (await new PrintSender(client, Fast).CheckAsync(recipe, Cancel)).Ignored);
    }

    private async Task AssertNoJobAsync()
    {
        using var client = Client("printer");
        await UntilAsync(() => client.GetJobsAsync("not-completed", cancellationToken: Cancel).GetAwaiter().GetResult() is { Status: IppStatus.Ok } answer && !answer.Jobs.Any());
    }

    private static (PrintPhase, int, int, int, int) Tuple(PrintProgress p) => (p.Phase, p.Sent, p.ToSend, p.Printed, p.ToPrint);

    /// <summary>The limit is for what never happens: a slow machine takes long to draw thirty pages.</summary>
    private static async Task UntilAsync(Func<bool> condition, Task<PrintOutcome>? printing = null)
    {
        for (var end = Environment.TickCount64 + 90_000; !condition(); await Task.Delay(10, Cancel))
        {
            // What a print that is over has to say is worth more than a wait for nothing.
            if (printing is { IsCompleted: true } && !condition()) Assert.Fail($"The print ended first: {await printing}");
            Assert.True(Environment.TickCount64 < end, "It never happened.");
        }
    }
}
