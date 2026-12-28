using System.Diagnostics;
using System.Net;

namespace PrinterApp.Scanning.Escl;

/// <summary>Tells a scan that is finished from one that stopped: "no page left" is also what a scanner says after a jam.</summary>
internal sealed class EsclEnding(EsclTransport transport, ScanTiming timing, string job, bool usesFeeder)
{
    private static readonly TimeSpan BetweenReadings = TimeSpan.FromMilliseconds(500);

    public static ScanException Failed(HttpStatusCode status) => new(ScanError.Failed) { Code = $"HTTP {(int)status}" };

    /// <returns>Null when nothing is wrong, or when the scanner does not tell.</returns>
    public async Task<ScanException?> FindProblemAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await transport.ReadStatusAsync(cancellationToken))?.ProblemOf(job, usesFeeder);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    /// <param name="answer">What the scanner said instead of giving a page.</param>
    /// <returns>False when the page is only not ready.</returns>
    /// <exception cref="ScanException">The scan stopped before its end.</exception>
    public async Task<bool> IsOverAsync(HttpStatusCode answer, int number, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            var status = await ReadStatusAsync(start, cancellationToken);
            if (status?.ProblemOf(job, usesFeeder) is { } problem) throw problem;
            var state = status?.JobStates.GetValueOrDefault(job);
            if (number == 1)
            {
                if (usesFeeder && status?.Scanner.Feeder == FeederState.Empty) throw status.Because(ScanError.FeederEmpty);
                return answer == HttpStatusCode.NotFound && state is "Processing" or "Pending" ? false : throw Failed(answer);
            }
            if (state == "Completed") return true;
            if (answer != HttpStatusCode.NotFound) throw Failed(answer);
            if (!usesFeeder || status?.Scanner.Feeder != FeederState.Loaded) return true;
            // Its status may be a little late.
            if (Stopwatch.GetElapsedTime(start) >= timing.Grace) throw status.Because(ScanError.SheetsLeft);
            await Task.Delay(BetweenReadings, cancellationToken);
        }
    }

    /// <returns>Null when the scanner answers without telling its state.</returns>
    private async Task<EsclStatus?> ReadStatusAsync(long start, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                return await transport.ReadStatusAsync(cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                if (Stopwatch.GetElapsedTime(start) >= timing.OutOfReach) throw new ScanException(ScanError.ContactLost, ex);
            }
            await Task.Delay(BetweenReadings, cancellationToken);
        }
    }
}
