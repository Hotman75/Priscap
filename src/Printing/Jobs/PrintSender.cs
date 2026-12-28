using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Rendering;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Jobs;

/// <summary>Sends prints to a printer over IPP. Reads no more than it needs, and changes no setting of the device.</summary>
/// <param name="client">Stays open: it belongs to the caller.</param>
public sealed class PrintSender(IppClient client, PrintTiming? timing = null)
{
    private readonly PrintTiming _timing = timing ?? new();

    /// <summary>Asks the printer what it would do of a print. Nothing is printed.</summary>
    /// <exception cref="PrintException">It would refuse it, or cannot be reached.</exception>
    public async Task<PrintCheck> CheckAsync(PrintRecipe recipe, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var copies = recipe.Settings.Copies <= recipe.MostCopies ? recipe.Settings.Copies : 1;
        var answer = await AskAsync(() => client.ValidateJobAsync(JobTicketWriter.Write(recipe, copies: copies), recipe.Format.MimeType(), cancellation));
        if (answer.Status == IppStatus.OperationNotSupported) return new(false, []);
        Refusals.ThrowIfRefused(answer);
        return new(true, IgnoredSettings.Read(answer.Unsupported));
    }

    /// <summary>
    /// Prints, and returns when the last page is out. Canceling stops the printer too: the method then still returns
    /// what became of the print, rather than throwing.
    /// </summary>
    /// <exception cref="PrintException">The printer refuses the print or is lost.</exception>
    /// <exception cref="Documents.DocumentException">A page cannot be drawn. The job it belongs to is canceled; the pages of the jobs before it are out, as told to <paramref name="progress"/>.</exception>
    public async Task<PrintOutcome> PrintAsync(PrintSource source, PrintRecipe recipe, IProgress<PrintProgress>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(recipe);
        var parts = PrintParts.Divide(source.Plan, recipe);
        var tracker = new ProgressTracker(progress, parts.Sum(p => p.Sides.Count), parts.Sum(p => p.Impressions), parts.Count, _timing.BriefStop);
        var writer = new PartWriter(source, recipe);
        tracker.Start();

        var ignored = new SortedSet<PrintSetting>();
        var (result, reasons) = (PrintResult.Completed, (IReadOnlyList<string>)[]);
        foreach (var part in parts)
        {
            if (cancellation.IsCancellationRequested)
            {
                result = PrintResult.Canceled;
                break;
            }
            PrintJob job;
            JobReading last;
            var firstTry = Environment.TickCount64;
            while (true)
            {
                job = new PrintJob(client, _timing, tracker);
                tracker.PartStarted();
                try
                {
                    last = await job.RunAsync(writer, part, JobTicketWriter.Write(recipe, source.Name, part.Copies), recipe, cancellation);
                    break;
                }
                // The page before may still keep the printer busy.
                catch (PrintException ex) when (ex.Error == PrintError.Busy && job.LeftNothing && part != parts[0] && Environment.TickCount64 - firstTry < _timing.LongestSilence.TotalMilliseconds)
                {
                    await Task.Delay(_timing.BetweenReadings, cancellation).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested && job.LeftNothing)
                {
                    last = JobReading.Forgotten with { State = JobReading.Canceled };
                    break;
                }
                catch (PrintException ex) when (part != parts[0])
                {
                    var error = ex.Error == PrintError.Unreachable ? PrintError.ContactLost : ex.Error;
                    throw new PrintException(error, ex) { Status = ex.Status, Settings = ex.Settings, Printed = tracker.Printed };
                }
            }
            ignored.UnionWith(job.Ignored);
            tracker.PartEnded(Impressions(part, last, job));
            reasons = last.Reasons;
            // A job forgotten once printed says nothing of the next pages: they still have to go.
            if (last.Result != PrintResult.Completed) result = last.Result!.Value;
            if (last.Result is PrintResult.Canceled or PrintResult.Aborted || (last.Result is PrintResult.Unknown && cancellation.IsCancellationRequested)) break;
        }
        return new(result, tracker.Printed, reasons) { Ignored = [.. ignored] };
    }

    /// <summary>Some printers count sheets, or nothing at all: a completed job is worth all its sides, but not the copies the printer refused.</summary>
    private static int Impressions(PrintPart part, JobReading last, PrintJob job) =>
        last.Result != PrintResult.Completed ? last.Printed
        : job.Ignored.Contains(PrintSetting.Copies) ? Math.Max(last.Printed, part.Sides.Count)
        : part.Impressions;

    private static async Task<IppResponse> AskAsync(Func<Task<IppResponse>> request)
    {
        try
        {
            return await request();
        }
        catch (IppTransportException ex)
        {
            throw Refusals.From(ex);
        }
        catch (IppFormatException ex)
        {
            throw new PrintException(PrintError.Refused, ex);
        }
    }
}
