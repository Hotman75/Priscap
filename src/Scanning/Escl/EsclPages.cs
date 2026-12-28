using System.Diagnostics;
using System.Net;

namespace PrinterApp.Scanning.Escl;

/// <summary>Takes the pages of one scan, one after the other.</summary>
internal sealed class EsclPages(EsclTransport transport, ScanTiming timing, string job, bool usesFeeder)
{
    private static readonly TimeSpan ShortPause = TimeSpan.FromMilliseconds(500);

    private readonly EsclWatch _watch = new(transport, timing, status => status.ProblemOf(job, usesFeeder));
    private readonly EsclEnding _ending = new(transport, timing, job, usesFeeder);

    /// <returns>Null when there is no page left.</returns>
    /// <exception cref="ScanException">The scan stopped before its end.</exception>
    public async Task<ScannedPage?> NextAsync(int number, CancellationToken cancellationToken)
    {
        long start = Stopwatch.GetTimestamp(), reached = start;
        long? troubled = null;
        while (true)
        {
            using var response = await AskAsync(reached, cancellationToken);
            var pause = ShortPause;
            if (response is not null)
            {
                reached = Stopwatch.GetTimestamp();
                if (response.StatusCode == HttpStatusCode.OK) return await PageContent.ReceiveAsync(response, number, timing.Stall, cancellationToken);
                if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                {
                    pause = RetryDelay.Of(response, timing);
                    // A page read before the problem may still come.
                    if (await _ending.FindProblemAsync(cancellationToken) is not { } problem) troubled = null;
                    else if (Stopwatch.GetElapsedTime(troubled ??= reached) >= timing.Grace) throw problem;
                }
                else if (await _ending.IsOverAsync(response.StatusCode, number, cancellationToken)) return null;
                if (Stopwatch.GetElapsedTime(start) > timing.Page) throw EsclEnding.Failed(response.StatusCode);
            }
            await Task.Delay(pause, cancellationToken);
        }
    }

    /// <returns>Null when the scanner was out of reach for a moment: it received nothing, so that it may be asked again.</returns>
    private async Task<HttpResponseMessage?> AskAsync(long reached, CancellationToken cancellationToken)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waiting.CancelAfter(timing.Page);
        using var watching = CancellationTokenSource.CreateLinkedTokenSource(waiting.Token);
        var asking = transport.NextPageAsync(job, waiting.Token);
        var problem = _watch.WaitForProblemAsync(watching.Token);
        try
        {
            if (await Task.WhenAny(asking, problem) == problem && problem.IsCompletedSuccessfully)
            {
                waiting.CancelAfter(timing.Grace);
                await Task.WhenAny(asking);
                if (!asking.IsCompletedSuccessfully)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    throw await problem;
                }
            }
            return await asking;
        }
        catch (HttpRequestException ex) when (EsclTransport.IsOutOfReach(ex))
        {
            if (Stopwatch.GetElapsedTime(reached) >= timing.OutOfReach) throw new ScanException(ScanError.ContactLost, ex);
            return null;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Asked again, the scanner might give the page after this one.
            throw new ScanException(ScanError.ContactLost, ex);
        }
        finally
        {
            await watching.CancelAsync();
            await Task.WhenAny(problem);
        }
    }
}
