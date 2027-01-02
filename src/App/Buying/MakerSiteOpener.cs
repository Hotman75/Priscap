using PrinterApp.App.Troubleshooting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Buying;

/// <summary>Opens the page of a maker when the user asks for it. Its address says nothing of the printer.</summary>
public sealed class MakerSiteOpener(ISystemBrowser browser, Action<Exception> report)
{
    /// <exception cref="BridgeException">No page is known for this model, or no browser opened.</exception>
    public async Task<Nothing> OpenAsync(string? model, CancellationToken cancellationToken)
    {
        if (MakerSites.Of(model) is not { Page: var page }) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        try
        {
            // The system may take its time to start a browser.
            await Task.Run(() => browser.Open(page), cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            report(error);
            throw new BridgeException(BridgeErrorCodes.SiteNotOpened);
        }
        return new Nothing();
    }
}
