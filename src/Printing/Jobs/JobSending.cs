using PrinterApp.Ipp.Client;
using PrinterApp.Printing.Rendering;

namespace PrinterApp.Printing.Jobs;

/// <summary>Sends the document of an open job, and listens meanwhile to what the printer says of it.</summary>
internal sealed class JobSending(IppClient client, JobFollower follower, PrintTiming timing, Action<JobReading> changed)
{
    private volatile JobReading? _completed;

    /// <summary>The job was called completed, and nothing said otherwise since. Too early to be believed alone: worth it only if the printer then forgets the job.</summary>
    public JobReading? Completed => _completed;

    /// <returns>The answer of the printer, or how the job ended if that came first, for example when canceled on the printer.</returns>
    /// <exception cref="PrintException">Neither the document nor the printer gives any news.</exception>
    public async Task<(IppResponse? Answer, JobReading? End)> SendAsync(int jobId, IppDocument document, WatchedStream content, CancellationToken cancellation)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        // The limit is held here, where it is known whether the printer still answers.
        var sending = client.SendDocumentAsync(jobId, document with { StallTimeout = Timeout.InfiniteTimeSpan }, cancellationToken: stop.Token);
        var watching = WatchAsync(jobId, content, stop.Token);
        try
        {
            await Task.WhenAny(sending, watching);
            if (watching.IsCompleted)
            {
                var end = await watching;
                if (end.Result is PrintResult.Canceled or PrintResult.Aborted || !sending.IsCompleted) return (null, end);
            }
            var answer = await sending;
            if (!answer.IsSuccess) return (answer, null);
            var told = JobReading.From(answer);
            if (told is { State: not null, Result: null }) _completed = null;
            return (answer, told is { State: not null, Result: not null } ? told : null);
        }
        finally
        {
            await stop.CancelAsync();
            await QuietlyAsync(watching);
            await QuietlyAsync(sending);
        }
    }

    /// <summary>
    /// Only believes the bad ends. Some printers do not know a job before its document is there,
    /// or call it completed while its pages are still arriving.
    /// </summary>
    private async Task<JobReading> WatchAsync(int jobId, WatchedStream content, CancellationToken cancellation)
    {
        var lastContact = Environment.TickCount64;
        while (true)
        {
            var wasWhole = content.IsWhole;
            var answer = await follower.ReadAsync(jobId, cancellation);
            if (answer.HasContact) lastContact = Environment.TickCount64;
            if (answer.Reading is { State: not null } reading)
            {
                changed(reading);
                if (reading.Result is PrintResult.Canceled or PrintResult.Aborted) return reading;
                _completed = reading.Result is PrintResult.Completed && wasWhole ? reading : null;
            }
            if (_completed is { } completed && content.Idle >= timing.LongestSilence) return completed;
            if (content.Idle >= timing.LongestStall)
            {
                if (answer.Reading is { Result: not null }) return answer.Reading with { State = null };
                if (Environment.TickCount64 - lastContact >= timing.LongestStall.TotalMilliseconds) throw new PrintException(PrintError.ContactLost, answer.Failure);
            }
            await Task.Delay(timing.BetweenReadings, cancellation);
        }
    }

    private static async Task QuietlyAsync(Task task) =>
        await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
}
