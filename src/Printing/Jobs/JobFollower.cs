using System.Net;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Jobs;

/// <summary>Asks the printer about a job whose document it has, until it is over.</summary>
internal sealed class JobFollower(IppClient client, PrintTiming timing)
{
    private bool _needsSomebody;

    /// <param name="isDoubtful">The document may not have arrived: a job that still waits for it is not waited for without end.</param>
    /// <param name="asksWhyStopped">False when nobody is told why: during a cancellation, each question would only take time.</param>
    /// <returns>How the job ended. A reading without a result only for a doubtful job that never started.</returns>
    /// <exception cref="PrintException">The printer has been silent for too long.</exception>
    public async Task<JobReading> FollowAsync(int jobId, Action<JobReading> changed, CancellationToken cancellation, bool isDoubtful = false, bool asksWhyStopped = true)
    {
        var (lastContact, lastReading) = (Environment.TickCount64, Environment.TickCount64);
        var lastMove = lastContact;
        JobReading? last = null;
        while (true)
        {
            var answer = await ReadAsync(jobId, cancellation, asksWhyStopped);
            var now = Environment.TickCount64;
            if (answer.HasContact) lastContact = now;
            if (answer.Reading is { } reading)
            {
                lastReading = now;
                // A forgotten job keeps the number of pages it was last known to have.
                last = reading.State is null && last is not null ? last with { State = null } : reading;
                changed(last);
                if (last.Result is not null) return last;
                if (last.Phase != PrintPhase.Waiting && !last.WaitsForDocument) lastMove = now;
                var patience = last.WaitsForDocument ? timing.LongestSilence : timing.LongestStall;
                if (isDoubtful && now - lastMove >= patience.TotalMilliseconds) return last;
            }
            if (now - lastContact >= timing.LongestSilence.TotalMilliseconds) throw new PrintException(PrintError.ContactLost, answer.Failure);
            // It answers, but never about the job.
            if (now - lastReading >= timing.LongestStall.TotalMilliseconds) return (last ?? JobReading.Forgotten) with { State = null };
            await Task.Delay(timing.BetweenReadings, cancellation);
        }
    }

    public async Task<JobAnswer> ReadAsync(int jobId, CancellationToken cancellation, bool asksWhyStopped = true)
    {
        try
        {
            var reading = JobReading.From(await client.GetJobAttributesAsync(jobId, JobReading.Attributes, cancellation));
            return new(reading is null || !asksWhyStopped ? reading : reading with { NeedsSomebody = await NeedsSomebodyAsync(reading, cancellation) });
        }
        catch (IppTransportException ex) when (ex.HttpStatus is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new(JobReading.Forgotten);
        }
        catch (Exception ex) when (ex is IppTransportException or IppFormatException)
        {
            return new(null, ex);
        }
    }

    /// <summary>Asked until it says so, then not again during the same stop.</summary>
    private async Task<bool> NeedsSomebodyAsync(JobReading reading, CancellationToken cancellation)
    {
        if (!reading.IsBareStop) return _needsSomebody = false;
        return _needsSomebody = _needsSomebody || await StopReason.NeedsSomebodyAsync(client, cancellation);
    }
}
