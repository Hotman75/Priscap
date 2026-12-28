using System.Globalization;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Rendering;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Jobs;

/// <summary>One job, from its first byte to its last page.</summary>
internal sealed class PrintJob(IppClient client, PrintTiming timing, ProgressTracker tracker)
{
    private const int ReadingsAfterCut = 5;

    private readonly JobFollower _follower = new(client, timing);
    private readonly SortedSet<PrintSetting> _ignored = [];
    private int? _id;
    private JobReading? _completedEarly;
    private bool _isDoubtful;
    private bool _isGivenUp;
    private volatile bool _isSent;
    private PartStream? _content;

    /// <summary>What the printer said it left aside when it took the job.</summary>
    public IReadOnlyCollection<PrintSetting> Ignored => _ignored;

    /// <summary>The printer opened no job and saw nothing of the document: it can be sent again without printing it twice.</summary>
    public bool LeftNothing => _id is null && _content is not { Content.HasStarted: true };

    public async Task<JobReading> RunAsync(PartWriter writer, PrintPart part, IppJobTicket ticket, PrintRecipe recipe, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        await using var content = new PartStream(writer, part, tracker.SideSent, cancellation);
        _content = content;
        try
        {
            var end = recipe.OpensJobFirst
                ? await OpenThenSendAsync(ticket, content, recipe, cancellation)
                : await SendAtOnceAsync(ticket, content, recipe, cancellation);
            if (end is not null) return end;
            _isSent = true;
            tracker.PartHandedOver();
            var last = await _follower.FollowAsync(_id!.Value, Tell, cancellation, _isDoubtful);
            if (last.Result is not null) return last.State is null ? _completedEarly ?? last : last;
            // The answer to the document was lost, and the job still waits for it.
            return await GiveUpAsync(content, new PrintException(PrintError.ContactLost), cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            tracker.Canceling();
            if (_id is { } id) return await CancelAsync(id);
            // Without a number nothing can be stopped, but a job cut before its end is dropped by the printer.
            return content.Content.IsWhole ? JobReading.Forgotten : JobReading.Forgotten with { State = JobReading.Canceled };
        }
        catch (Exception ex) when (_id is { } id && !_isGivenUp && ex is not PrintException { Error: PrintError.ContactLost })
        {
            await CancelAsync(id);
            throw;
        }
    }

    /// <returns>How the job ended, or null when it has to be followed.</returns>
    private async Task<JobReading?> OpenThenSendAsync(IppJobTicket ticket, PartStream content, PrintRecipe recipe, CancellationToken cancellation)
    {
        using (var patience = new Patience(() => timing.ForNumber, cancellation))
        {
            var opened = await AskAsync(() => client.CreateJobAsync(ticket, patience.Token));
            _id = Taken(opened) ?? throw new PrintException(PrintError.Refused) { Status = opened.Status };
        }
        cancellation.ThrowIfCancellationRequested();
        content.Start();
        try
        {
            var sending = new JobSending(client, _follower, timing, Tell);
            var (answer, end) = await sending.SendAsync(_id.Value, new(content.Content, recipe.Format.MimeType()), content.Content, cancellation);
            _completedEarly = sending.Completed;
            if (answer is null)
            {
                return end!.Result == PrintResult.Unknown && !content.Content.IsWhole
                    ? await GiveUpAsync(content, new PrintException(PrintError.ContactLost), cancellation)
                    : end;
            }
            if (!answer.IsSuccess) return await GiveUpAsync(content, Refusals.From(answer), cancellation);
            Taken(answer);
            return end;
        }
        catch (IppTransportException ex) when (ex.HttpStatus is not null)
        {
            return await GiveUpAsync(content, Refusals.From(ex), cancellation);
        }
        catch (Exception ex) when (ex is IppTransportException or IppFormatException)
        {
            if (!content.Content.IsWhole) return await GiveUpAsync(content, new PrintException(PrintError.ContactLost, ex), cancellation);
            // The document has left and only the answer is missing: the job itself will tell.
            _isDoubtful = true;
            return null;
        }
        catch (PrintException ex) when (ex.Error == PrintError.ContactLost)
        {
            // Some printers answer one question at a time: this one may be heard again now that the document is cut.
            return await GiveUpAsync(content, ex, cancellation);
        }
    }

    /// <summary>For the printers that only take a job and its document together. Nothing is known of the job until all of it is there.</summary>
    private async Task<JobReading?> SendAtOnceAsync(IppJobTicket ticket, PartStream content, PrintRecipe recipe, CancellationToken cancellation)
    {
        // Settles the version of IPP: a document that has left cannot be sent a second time.
        await AskAsync(() => client.GetPrinterAttributesAsync(["ipp-versions-supported"], cancellationToken: cancellation));
        content.Start();
        using var patience = new Patience(() => content.Content.IsWhole ? timing.ForNumber : TimeSpan.Zero, cancellation);
        var document = new IppDocument(content.Content, recipe.Format.MimeType()) { StallTimeout = timing.LongestStall };
        IppResponse answer;
        try
        {
            answer = await AskAsync(() => client.PrintJobAsync(ticket, document, patience.Token));
        }
        catch (PrintException ex) when (content.Content.HasStarted && LeavesInDoubt(ex))
        {
            throw new PrintException(PrintError.ContactLost, ex.InnerException);
        }
        _id = Taken(answer);
        cancellation.ThrowIfCancellationRequested();
        if (_id is null) return JobReading.Forgotten;
        return JobReading.From(answer) is { State: not null, Result: not null } end ? end : null;
    }

    /// <summary>
    /// Leaves no job behind, unless it ended by itself: a printer told to stop may cut the connection or refuse the document first,
    /// and only then update the job. Another one reports an error for a job that it prints to the end.
    /// </summary>
    /// <exception cref="PrintException">The given failure, when the job says nothing better.</exception>
    private async Task<JobReading> GiveUpAsync(PartStream content, PrintException failure, CancellationToken cancellation)
    {
        var id = _id!.Value;
        JobReading? last = null;
        for (var i = 0; i < ReadingsAfterCut; i++)
        {
            last = (await _follower.ReadAsync(id, cancellation, asksWhyStopped: false)).Reading;
            if (last?.Result is PrintResult.Canceled or PrintResult.Aborted) return last;
            await Task.Delay(timing.BetweenReadings, cancellation);
        }
        var isRunning = last is { HasBegun: true };
        if (last?.Result != PrintResult.Completed) last = await CancelAsync(id);
        _isGivenUp = true;
        if (!content.Content.IsWhole) throw failure;
        return last.Result switch
        {
            PrintResult.Completed => last,
            // It has the whole document, and nothing proves that it stopped.
            PrintResult.Unknown when isRunning || !IsPlainRefusal(failure) => throw new PrintException(PrintError.ContactLost, failure) { Status = failure.Status },
            _ => throw failure,
        };
    }

    /// <summary>The printer says what is wrong with the request itself (4xx), as opposed to an error of its own, which may come while it prints.</summary>
    private static bool IsPlainRefusal(PrintException failure) =>
        failure.Status is { } status ? (int)status is >= 0x0400 and < 0x0500
        : failure.InnerException is IppTransportException { HttpStatus: { } http } && (int)http is >= 400 and < 500;

    /// <summary>The document left at least in part, and nothing proves that the printer dropped it.</summary>
    private static bool LeavesInDoubt(PrintException failure) => failure.InnerException switch
    {
        IppFormatException => true,
        IppTransportException { HttpStatus: { } status } => (int)status >= 500 && status != System.Net.HttpStatusCode.ServiceUnavailable,
        IppTransportException => failure.Error == PrintError.Unreachable,
        _ => false,
    };

    private void Tell(JobReading reading)
    {
        if (_isSent && reading.Result is null) _completedEarly = null;
        tracker.Read(reading, _isSent);
    }

    private Task<JobReading> CancelAsync(int id) =>
        new JobCanceler(client, _follower, timing).CancelAsync(id, r => tracker.Read(r, isSent: true));

    /// <returns>The number of the job, if the printer gives it.</returns>
    private int? Taken(IppResponse answer)
    {
        Refusals.ThrowIfRefused(answer);
        _ignored.UnionWith(IgnoredSettings.Read(answer.Unsupported));
        if (answer.Job.TryGetFirst("job-id", out var id) && id.AsInteger() is { } number) return number;
        return answer.Job.TryGetFirst("job-uri", out var address) && address.AsText() is { } text
            && int.TryParse(text[(text.LastIndexOf('/') + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out number) ? number : null;
    }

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
