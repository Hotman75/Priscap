using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Jobs;

/// <summary>Stops a job, and insists while the printer is only busy.</summary>
internal sealed class JobCanceler(IppClient client, JobFollower follower, PrintTiming timing)
{
    /// <returns>How the job ended, <see cref="PrintResult.Unknown"/> when the printer does not say it in time.</returns>
    public async Task<JobReading> CancelAsync(int jobId, Action<JobReading> changed)
    {
        using var limit = new CancellationTokenSource(timing.AfterCancel);
        var (isAccepted, isForgotten, last) = (false, false, JobReading.Forgotten);
        try
        {
            isAccepted = await AskAsync(jobId, limit.Token);
            last = await follower.FollowAsync(jobId, r => changed(last = r), limit.Token, asksWhyStopped: false);
            isForgotten = last.State is null;
        }
        catch (Exception ex) when (ex is PrintException or OperationCanceledException)
        {
            last = last with { State = null };
        }
        // A printer may forget a canceled job at once, or call it aborted.
        return last.Result == PrintResult.Aborted || (isForgotten && isAccepted) ? last with { State = JobReading.Canceled } : last;
    }

    private async Task<bool> AskAsync(int jobId, CancellationToken cancellation)
    {
        while (true)
        {
            try
            {
                var answer = await client.CancelJobAsync(jobId, cancellation);
                if (answer.IsSuccess) return true;
                if (!IsPassing(answer.Status)) return false;
            }
            catch (Exception ex) when (ex is IppTransportException or IppFormatException)
            {
                // Asked again below: a job that nobody stops goes on to its last page.
            }
            await Task.Delay(timing.BetweenReadings, cancellation);
        }
    }

    private static bool IsPassing(IppStatus status) => status
        is IppStatus.Busy or IppStatus.TemporaryError or IppStatus.ServiceUnavailable or IppStatus.InternalError or IppStatus.DeviceError or IppStatus.Timeout;
}
