using System.Diagnostics;

namespace PrinterApp.Scanning.Escl;

/// <summary>Finds out what became of a request to scan that got no answer, and leaves no scan waiting for nobody.</summary>
internal sealed class UnansweredStart(EsclTransport transport, ScanTiming timing)
{
    private const int Looks = 10;

    /// <summary>The age of a scan may be a whole number of seconds, and a scanner may take a moment to create it.</summary>
    private static readonly TimeSpan AgeMargin = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The scanner may list the scan, or notice its feeder, only a moment later. The user may cancel meanwhile: what waits is still stopped.
    /// </summary>
    /// <param name="before">What the scanner listed before the request, or null when unknown.</param>
    /// <param name="asked">When the request left, by the clock of <see cref="Stopwatch"/>.</param>
    /// <returns>Null when the scanner does not tell its state either.</returns>
    public async Task<ScanException?> ExplainAsync(EsclStatus? before, long asked, ScanSource source, CancellationToken user)
    {
        using var limit = new CancellationTokenSource(timing.Stop);
        var start = Stopwatch.GetTimestamp();
        EsclStatus? last = null;
        while (true)
        {
            // Somebody who leaves during a reading gets one more: the scan may be listed since.
            var hasLeft = user.IsCancellationRequested;
            last = await StatusAsync(limit.Token) ?? last;
            var started = last is null ? [] : StartedSince(before, last);
            var problem = source == ScanSource.Glass ? null : last?.FeederProblem();
            // A problem may be told before the scan it stopped is listed.
            if (started.Count > 0 || (problem is not null && before is null) || hasLeft || limit.IsCancellationRequested
                || Stopwatch.GetElapsedTime(start) >= timing.Grace)
            {
                await StopWaitingAsync(before, last, asked);
                if (last is null) return null;
                // A feeder that has just given its last sheet is empty too.
                if (source != ScanSource.Glass && started.Count == 0 && last.Scanner.Feeder == FeederState.Empty) problem ??= last.Because(ScanError.FeederEmpty);
                return problem ?? last.Because(ScanError.NotStarted);
            }
            await Task.Delay(timing.Grace / Looks, user).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>For a user who has already left: looks only once.</summary>
    public async Task StopAsync(EsclStatus? before, long asked)
    {
        using var limit = new CancellationTokenSource(timing.Stop);
        if (await StatusAsync(limit.Token) is { } now) await StopWaitingAsync(before, now, asked);
    }

    /// <summary>
    /// Nothing says whose scan it is: only one as old as the request is stopped. One that already reads its pages may be somebody else's, and is left alone:
    /// the scanner gives it up by itself when nobody asks for its pages.
    /// </summary>
    private async Task StopWaitingAsync(EsclStatus? before, EsclStatus? now, long asked)
    {
        if (now is null || OnlyWaiting(before, now) is not { } job || !EsclStarter.IsIdentifier(job)) return;
        using var limit = new CancellationTokenSource(timing.Stop);
        if (await AgeAsync(before, job, limit.Token) is { } age && (Stopwatch.GetElapsedTime(asked) - age).Duration() <= AgeMargin) await transport.StopAsync(job);
    }

    /// <summary>Two readings tell the unit of the age. One that fails, or that comes too slowly to tell, is done again.</summary>
    /// <returns>Null when the scanner does not tell the age, or when this scan is no longer the only one that waits.</returns>
    private async Task<TimeSpan?> AgeAsync(EsclStatus? before, string job, CancellationToken limit)
    {
        (int Age, long Asked, long Received)? first = null;
        while (!limit.IsCancellationRequested)
        {
            var asked = Stopwatch.GetTimestamp();
            if (await StatusAsync(limit) is { } status)
            {
                var received = Stopwatch.GetTimestamp();
                if (OnlyWaiting(before, status) != job || !status.JobAges.TryGetValue(job, out var age)) return null;
                if (first is not { } earlier) first = (age, asked, received);
                else if (ScanAge.Of(earlier.Age, age, Stopwatch.GetElapsedTime(earlier.Received, asked), Stopwatch.GetElapsedTime(earlier.Asked, received)) is { } known) return known;
            }
            await Task.Delay(timing.BetweenAges, limit).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
        return null;
    }

    /// <returns>Null when nothing new waits, or when somebody else asked for a scan at the same time.</returns>
    private static string? OnlyWaiting(EsclStatus? before, EsclStatus now) => StartedSince(before, now) is [var job] && now.JobStates[job] == "Pending" ? job : null;

    private static List<string> StartedSince(EsclStatus? before, EsclStatus now) => before is null ? []
        : [.. now.JobStates.Where(j => !before.JobStates.ContainsKey(j.Key) && j.Value is not ("Completed" or "Canceled" or "Aborted")).Select(j => j.Key)];

    private async Task<EsclStatus?> StatusAsync(CancellationToken limit)
    {
        try
        {
            return await transport.ReadStatusAsync(limit);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return null;
        }
    }
}
