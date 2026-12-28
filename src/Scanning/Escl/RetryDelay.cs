namespace PrinterApp.Scanning.Escl;

internal static class RetryDelay
{
    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(1);

    /// <summary>What the scanner asks for, within reason.</summary>
    public static TimeSpan Of(HttpResponseMessage response, ScanTiming timing)
    {
        var asked = response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero ? delta : Usual;
        return asked < timing.LongestRetry ? asked : timing.LongestRetry;
    }
}
