using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Troubleshooting;

/// <summary>Prepares a public report in the browser. The user reads it there, and is the one who publishes it.</summary>
public sealed class ProblemReport(string repository, ISystemBrowser browser, Action<Exception> report)
{
    /// <summary>Far more than a summary needs. The site refuses very long addresses.</summary>
    private const int LongestSummary = 1200;

    /// <exception cref="BridgeException">No browser opened.</exception>
    public async Task<Nothing> OpenAsync(TroubleReport asked, CancellationToken cancellationToken)
    {
        var page = PageOf(asked.Summary);
        try
        {
            // The system may take its time to start a browser.
            await Task.Run(() => browser.Open(page), cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            report(error);
            throw new BridgeException(BridgeErrorCodes.BrowserNotOpened);
        }
        return new Nothing();
    }

    private Uri PageOf(string summary) =>
        new($"{repository}/issues/new?body={Uri.EscapeDataString(summary[..Math.Min(summary.Length, LongestSummary)])}");
}
