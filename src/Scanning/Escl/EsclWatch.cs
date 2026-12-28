namespace PrinterApp.Scanning.Escl;

/// <summary>Reads the status while a page is awaited: a scanner that stops may leave the request without an answer.</summary>
internal sealed class EsclWatch(EsclTransport transport, ScanTiming timing, Func<EsclStatus, ScanException?> findProblem)
{
    /// <summary>Lasts until something is wrong, or until it is canceled.</summary>
    public async Task<ScanException> WaitForProblemAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            await Task.Delay(timing.BetweenChecks, cancellationToken);
            try
            {
                if (await transport.ReadStatusAsync(cancellationToken) is { } status && findProblem(status) is { } problem) return problem;
            }
            catch (HttpRequestException)
            {
                // Some scanners take one connection at a time. That of the page tells by itself when the scanner is lost.
            }
        }
    }
}
