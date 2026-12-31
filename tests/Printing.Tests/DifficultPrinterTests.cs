using System.Diagnostics;
using System.Net;
using PrinterApp.Imaging;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;
using static PrinterApp.Printing.Tests.ScriptedPrinter;

namespace PrinterApp.Printing.Tests;

/// <summary>Printers that lie, forget, stall or hang up. What is told to the user must stay true.</summary>
public sealed class DifficultPrinterTests
{
    private const int Pending = 3, Printing = 5, Stopped = 6, CanceledJob = 7, AbortedJob = 8, Completed = 9;

    private static readonly PrintTiming Fast = new()
    {
        BetweenReadings = TimeSpan.FromMilliseconds(30),
        LongestSilence = TimeSpan.FromSeconds(1.5),
        LongestStall = TimeSpan.FromSeconds(20),
        BriefStop = TimeSpan.Zero,
        AfterCancel = TimeSpan.FromSeconds(3),
        ForNumber = TimeSpan.FromSeconds(3),
    };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pages_after_a_forgotten_one_are_still_sent()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.RefuseAsync(IppStatus.NotFound);
            else await TakeAsync(e, Printing);
        });
        Assert.Equal(PrintResult.Unknown, (await PrintAsync(printer, 3, format: PrintFormat.Jpeg)).Result);
        Assert.Equal(3, printer.WholeDocuments);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task What_is_said_too_early_does_not_cut_the_document(bool saysCompleted)
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes)
                await (saysCompleted ? e.AnswerAsync(Job(1, Completed, 1)) : e.RefuseAsync(IppStatus.NotFound));
            else await TakeAsync(e, saysCompleted ? Printing : Completed, pause: 25);
        });
        Assert.Equal(PrintResult.Completed, (await PrintAsync(printer, 3)).Result);
        Assert.Equal(1, printer.WholeDocuments);
    }

    [Fact]
    public async Task A_printer_out_of_paper_is_waited_for_as_long_as_it_answers()
    {
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadSomeAsync(200_000);
                await Task.Delay(3000);
            }
            if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(self!.WholeDocuments == 0 ? Job(1, Stopped, 1) : Job(1, Completed, 12));
            else await TakeAsync(e, Printing);
        });
        // Every other limit is shorter than the wait.
        var outcome = await PrintAsync(printer, 12, timing: Fast with { LongestStall = TimeSpan.FromSeconds(1) }, stall: 1);
        Assert.Equal((PrintResult.Completed, 12), (outcome.Result, outcome.Printed));
    }

    [Fact]
    public async Task A_lost_answer_does_not_mean_that_nothing_was_printed()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation != IppOperation.PrintJob)
            {
                await e.AnswerAsync(null);
                return;
            }
            await e.ReadDocumentAsync();
            e.Cut();
        });
        Assert.Equal(PrintError.ContactLost, (await Assert.ThrowsAsync<PrintException>(() => PrintAsync(printer, 2, opensJobFirst: false))).Error);
    }

    [Theory]
    [InlineData(null, PrintResult.Unknown)]
    [InlineData("ipp://printer/jobs/41", PrintResult.Completed)]
    public async Task A_job_without_a_number_is_not_called_refused(string? address, PrintResult expected)
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(Job(41, Completed, 2));
            else if (e.Operation == IppOperation.PrintJob)
            {
                await e.ReadDocumentAsync();
                await e.AnswerAsync(address is null ? null : new IppAttributes().Add("job-uri", IppValue.Text(IppTag.Uri, address)));
            }
            else await e.AnswerAsync(null);
        });
        Assert.Equal(expected, (await PrintAsync(printer, 2, opensJobFirst: false)).Result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Canceling_before_the_number_is_known_still_stops_the_job(bool opensJobFirst)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation is IppOperation.CreateJob or IppOperation.PrintJob)
            {
                if (e.Operation == IppOperation.PrintJob) await e.ReadDocumentAsync();
                await stop.CancelAsync();
                await Task.Delay(500);
                await e.AnswerAsync(Job(1, Pending));
            }
            else await e.AnswerAsync(Job(1, self!.Count(IppOperation.CancelJob) > 0 ? CanceledJob : Printing));
        });
        Assert.Equal(PrintResult.Canceled, (await PrintAsync(printer, 1, opensJobFirst: opensJobFirst, cancel: stop.Token)).Result);
        Assert.Equal(1, printer.Count(IppOperation.CancelJob));
    }

    [Fact]
    public async Task A_refused_document_leaves_no_job_behind()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                await e.RefuseAsync(IppStatus.DocumentFormatNotSupported);
            }
            else await e.AnswerAsync(Job(1, Pending));
        });
        Assert.Equal(PrintError.FormatRefused, (await Assert.ThrowsAsync<PrintException>(() => PrintAsync(printer, 1))).Error);
        Assert.Equal(1, printer.Count(IppOperation.CancelJob));
    }

    [Theory]
    [InlineData(CanceledJob, true)]
    [InlineData(Printing, false)]
    public async Task A_connection_cut_in_the_middle_is_explained_by_the_job(int stateAfter, bool isCanceled)
    {
        var isCut = false;
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadSomeAsync(200_000);
                Volatile.Write(ref isCut, true);
                e.Cut();
            }
            else await e.AnswerAsync(Job(1, Volatile.Read(ref isCut) ? stateAfter : Printing));
        });
        var printing = PrintAsync(printer, 40);
        if (isCanceled) Assert.Equal(PrintResult.Canceled, (await printing).Result);
        else
        {
            Assert.Equal(PrintError.ContactLost, (await Assert.ThrowsAsync<PrintException>(() => printing)).Error);
            Assert.True(printer.Count(IppOperation.CancelJob) > 0);
        }
    }

    [Fact]
    public async Task Canceling_is_asked_again_to_a_busy_printer()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            var asked = self!.Count(IppOperation.CancelJob);
            if (e.Operation == IppOperation.CancelJob && asked < 3) await e.RefuseAsync(IppStatus.Busy);
            else await TakeAsync(e, asked >= 3 ? CanceledJob : Printing);
            if (e.Operation == IppOperation.GetJobAttributes && self.WholeDocuments > 0) await stop.CancelAsync();
        });
        Assert.Equal(PrintResult.Canceled, (await PrintAsync(printer, 1, cancel: stop.Token)).Result);
        Assert.Equal(3, printer.Count(IppOperation.CancelJob));
    }

    [Fact]
    public async Task Copies_that_were_ignored_are_told_and_not_counted()
    {
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation == IppOperation.CreateJob)
                await e.AnswerAsync(Job(1, Pending), IppStatus.OkIgnoredOrSubstitutedAttributes, new IppAttributes().Add("copies", IppValue.Integer(5)));
            else if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(self!.WholeDocuments > 0 ? Job(1, Completed, 1) : Job(1, Printing));
            else await TakeAsync(e, Printing);
        });
        var outcome = await PrintAsync(printer, 1, copies: 5);
        Assert.Equal((PrintResult.Completed, 1), (outcome.Result, outcome.Printed));
        Assert.Equal([PrintSetting.Copies], outcome.Ignored);
    }

    [Fact]
    public async Task An_old_printer_gets_its_first_print()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.PrintJob) await e.ReadDocumentAsync();
            if (e.Message.Version.Major == 2) await e.RefuseAsync(IppStatus.VersionNotSupported);
            else await e.AnswerAsync(e.Operation == IppOperation.PrintJob ? Job(1, Printing) : Job(1, Completed, 2));
        });
        Assert.Equal(PrintResult.Completed, (await PrintAsync(printer, 2, opensJobFirst: false)).Result);
        Assert.Equal(1, printer.Count(IppOperation.PrintJob));
    }

    [Theory]
    [InlineData(IppStatus.OperationNotSupported)]
    [InlineData(IppStatus.Gone)]
    public async Task A_printer_that_will_not_speak_of_the_job_is_not_lost(IppStatus status)
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.RefuseAsync(status);
            else await TakeAsync(e, Printing);
        });
        Assert.Equal(PrintResult.Unknown, (await PrintAsync(printer, 2)).Result);
    }

    [Fact]
    public async Task An_end_told_with_the_answer_is_enough()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.RefuseAsync(IppStatus.NotFound);
            else await TakeAsync(e, Completed);
        });
        var clock = Stopwatch.StartNew();
        Assert.Equal(PrintResult.Completed, (await PrintAsync(printer, 2)).Result);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_long_name_is_cut_between_two_characters()
    {
        byte[] name = [];
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.CreateJob) name = e.Message.Group(IppTag.OperationAttributes)["job-name"][0].Raw.ToArray();
            await TakeAsync(e, Completed);
        });
        await PrintAsync(printer, 1, name: "a" + new string('é', 240));
        Assert.Equal("a" + new string('é', 127), System.Text.Encoding.UTF8.GetString(name));
    }

    [Fact]
    public void Names_of_documents_stay_out_of_the_logs()
    {
        using var document = new ColoredDocument(1);
        var recipe = Recipe(PrintFormat.PwgRaster, true, 1);
        Assert.DoesNotContain("secret", (PrintingTest.Source(document, recipe) with { Name = "secret" }).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret", JobTicketWriter.Write(recipe, "secret").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret", new IppDocument(Stream.Null, "image/jpeg") { Name = "secret" }.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pages_that_came_out_are_still_counted_when_the_job_is_forgotten(bool isCanceled)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        ScriptedPrinter? self = null;
        var readings = 0;
        using var printer = self = new(async e =>
        {
            if (e.Operation != IppOperation.GetJobAttributes) await TakeAsync(e, Printing, pause: isCanceled ? 60 : 0);
            // Forgotten only once its ten pages were told, however fast or slow the machine is.
            else if (isCanceled ? self!.Count(IppOperation.CancelJob) > 0 : self!.WholeDocuments > 0 && Volatile.Read(ref readings) > 0) await e.RefuseAsync(IppStatus.NotFound);
            else
            {
                await e.AnswerAsync(Job(1, Printing, 10));
                if (Interlocked.Increment(ref readings) == 3 && isCanceled) await stop.CancelAsync();
            }
        });
        Assert.Equal(10, (await PrintAsync(printer, 12, cancel: stop.Token)).Printed);
    }

    [Fact]
    public async Task A_job_called_completed_too_early_is_followed_to_its_real_end()
    {
        var isAnswered = false;
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(Job(1, Volatile.Read(ref isAnswered) ? AbortedJob : Completed));
            else if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                await Task.Delay(400);
                Volatile.Write(ref isAnswered, true);
                await e.AnswerAsync(Job(1, Printing));
            }
            else await TakeAsync(e, Printing);
        });
        Assert.Equal(PrintResult.Aborted, (await PrintAsync(printer, 1)).Result);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, PrintError.Refused)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PrintError.Busy)]
    [InlineData(null, PrintError.ContactLost)]
    public async Task A_job_that_never_gets_its_document_is_canceled(HttpStatusCode? status, PrintError expected)
    {
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation != IppOperation.SendDocument) await e.AnswerAsync(Job(1, self!.Count(IppOperation.CancelJob) > 0 ? CanceledJob : Pending).Add("job-state-reasons", IppValue.Text(IppTag.Keyword, "job-incoming")));
            else
            {
                await e.ReadDocumentAsync();
                if (status is { } code) e.Fail(code);
                else e.Cut();
            }
        });
        Assert.Equal(expected, (await Assert.ThrowsAsync<PrintException>(() => PrintAsync(printer, 1))).Error);
        Assert.Equal(1, printer.Count(IppOperation.CancelJob));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pages_already_out_are_told_with_the_failure(bool isBusy)
    {
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation == IppOperation.CreateJob && self!.Count(IppOperation.CreateJob) >= 2)
            {
                if (isBusy) await e.RefuseAsync(IppStatus.Busy);
                else e.Cut();
            }
            else if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(Job(1, Completed, 1));
            else await TakeAsync(e, Printing);
        });
        var failure = await Assert.ThrowsAsync<PrintException>(() => PrintAsync(printer, 3, format: PrintFormat.Jpeg));
        Assert.Equal((isBusy ? PrintError.Busy : PrintError.ContactLost, 1), (failure.Error, failure.Printed));
    }

    [Fact]
    public async Task A_printer_busy_between_two_pages_gets_the_next_one_later()
    {
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation == IppOperation.CreateJob && self!.Count(IppOperation.CreateJob) is 2 or 3) await e.RefuseAsync(IppStatus.Busy);
            else await TakeAsync(e, Completed);
        });
        var outcome = await PrintAsync(printer, 2, format: PrintFormat.Jpeg);
        Assert.Equal((PrintResult.Completed, 2, 2), (outcome.Result, outcome.Printed, printer.WholeDocuments));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_document_that_stops_leaving_is_canceled(bool answersMeanwhile)
    {
        var isSending = false;
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                Volatile.Write(ref isSending, true);
                await e.ReadSomeAsync(200_000);
                await Task.Delay(3000);
                Volatile.Write(ref isSending, false);
                e.Cut();
            }
            else if (!answersMeanwhile && Volatile.Read(ref isSending)) e.Cut();
            else if (answersMeanwhile && e.Operation == IppOperation.GetJobAttributes) await e.RefuseAsync(IppStatus.OperationNotSupported);
            else await e.AnswerAsync(Job(1, Pending));
        });
        var printing = PrintAsync(printer, 40, timing: Fast with { LongestStall = TimeSpan.FromSeconds(1) });
        Assert.Equal(PrintError.ContactLost, (await Assert.ThrowsAsync<PrintException>(() => printing)).Error);
        Assert.True(printer.Count(IppOperation.CancelJob) > 0);
    }

    [Fact]
    public async Task A_missing_answer_is_not_waited_for_once_the_job_is_completed()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.GetJobAttributes) await e.AnswerAsync(Job(1, Completed, 1));
            else if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                await Task.Delay(20_000, Cancel);
            }
            else await TakeAsync(e, Printing);
        });
        var clock = Stopwatch.StartNew();
        Assert.Equal(PrintResult.Completed, (await PrintAsync(printer, 1, format: PrintFormat.Jpeg)).Result);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_job_printed_to_its_end_is_not_called_refused()
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                await e.RefuseAsync(IppStatus.InternalError);
            }
            else if (e.Operation == IppOperation.CancelJob) await e.RefuseAsync(IppStatus.NotPossible);
            else await e.AnswerAsync(Job(1, e.Operation == IppOperation.CreateJob ? Pending : Completed, 1));
        });
        Assert.Equal(PrintResult.Completed, (await PrintAsync(printer, 1)).Result);
    }

    [Fact]
    public async Task A_job_that_does_not_stop_is_not_called_canceled()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            await TakeAsync(e, Printing);
            if (e.Operation == IppOperation.GetJobAttributes && self!.WholeDocuments > 0) await stop.CancelAsync();
        });
        Assert.Equal(PrintResult.Unknown, (await PrintAsync(printer, 1, cancel: stop.Token)).Result);
    }

    [Theory]
    [InlineData(IppStatus.Busy)]
    [InlineData(IppStatus.InternalError)]
    [InlineData(IppStatus.NotPossible)]
    public async Task A_document_that_may_be_printing_is_neither_refused_nor_sent_again(IppStatus status)
    {
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                if (e.Job == 1) await e.AnswerAsync(Job(1, Completed, 1));
                else await e.RefuseAsync(status);
            }
            else if (e.Operation == IppOperation.CancelJob) await e.RefuseAsync(IppStatus.NotPossible);
            else if (e.Operation == IppOperation.CreateJob) await e.AnswerAsync(Job(e.NextJob(), Pending));
            else await e.AnswerAsync(Job(e.Job, e.Job == 1 ? Completed : Printing, 1));
        });
        var failure = await Assert.ThrowsAsync<PrintException>(() => PrintAsync(printer, 2, format: PrintFormat.Jpeg));
        Assert.Equal((PrintError.ContactLost, 2), (failure.Error, printer.WholeDocuments));
    }

    [Fact]
    public async Task Canceling_while_a_busy_printer_is_waited_for_sends_nothing_more()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        ScriptedPrinter? self = null;
        using var printer = self = new(async e =>
        {
            if (e.Operation == IppOperation.CreateJob && self!.Count(IppOperation.CreateJob) >= 2)
            {
                await stop.CancelAsync();
                await e.RefuseAsync(IppStatus.Busy);
            }
            else await TakeAsync(e, Completed);
        });
        var outcome = await PrintAsync(printer, 3, format: PrintFormat.Jpeg, cancel: stop.Token);
        Assert.Equal((PrintResult.Canceled, 1, 2), (outcome.Result, outcome.Printed, printer.Count(IppOperation.CreateJob)));
    }

    [Fact]
    public async Task A_printer_that_contradicts_itself_then_forgets_is_not_believed()
    {
        var isAnswered = false;
        var readings = 0;
        using var printer = new ScriptedPrinter(async e =>
        {
            if (e.Operation == IppOperation.SendDocument)
            {
                await e.ReadDocumentAsync();
                await Task.Delay(400);
                Volatile.Write(ref isAnswered, true);
                await e.AnswerAsync(Job(1, Printing));
            }
            else if (e.Operation != IppOperation.GetJobAttributes) await TakeAsync(e, Printing);
            else if (!Volatile.Read(ref isAnswered)) await e.AnswerAsync(Job(1, Completed));
            else if (Interlocked.Increment(ref readings) < 3) await e.AnswerAsync(Job(1, Stopped));
            else await e.RefuseAsync(IppStatus.NotFound);
        });
        Assert.Equal(PrintResult.Unknown, (await PrintAsync(printer, 1)).Result);
    }

    /// <summary>Takes what is sent, and says the job is in this state.</summary>
    private static async Task TakeAsync(Exchange exchange, int state, int pause = 0)
    {
        if (exchange.Operation is IppOperation.SendDocument or IppOperation.PrintJob) await exchange.ReadDocumentAsync(pause);
        await exchange.AnswerAsync(Job(1, exchange.Operation == IppOperation.CreateJob ? Pending : state));
    }

    private static PrintRecipe Recipe(PrintFormat format, bool opensJobFirst, int copies) =>
        new(new PrintSettings { Color = PrintColor.BlackAndWhite, Copies = copies }, new(PrintColor.BlackAndWhite, "monochrome", RecipeEvidence.Announced), format, 300, false, SheetBack.Normal, [])
        {
            Announced = new(true, true, true, true, true),
            MostCopies = 99,
            OpensJobFirst = opensJobFirst,
        };

    private static async Task<PrintOutcome> PrintAsync(
        ScriptedPrinter printer, int pages, PrintFormat format = PrintFormat.PwgRaster, bool opensJobFirst = true, int copies = 1,
        PrintTiming? timing = null, double stall = 30, string name = "Test", CancellationToken? cancel = null)
    {
        using var client = new IppClient(printer.Address, new() { DocumentStallTimeout = TimeSpan.FromSeconds(stall), AnswerTimeout = TimeSpan.FromSeconds(5) });
        using var document = new NoiseDocument(pages);
        var recipe = Recipe(format, opensJobFirst, copies);
        return await new PrintSender(client, timing ?? Fast)
            .PrintAsync(PrintingTest.Source(document, recipe) with { Name = name }, recipe, cancellation: cancel ?? Cancel)
            .WaitAsync(TimeSpan.FromSeconds(60), Cancel);
    }
}
