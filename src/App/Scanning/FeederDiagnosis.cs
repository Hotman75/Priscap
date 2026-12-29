using PrinterApp.Scanning;

namespace PrinterApp.App.Scanning;

/// <summary>
/// Finds why the feeder gave nothing when the scan itself does not say. Seen on a real printer: the sheets were
/// not caught, the scanner went on saying that all was well, and only the alerts of the printer told the truth.
/// </summary>
/// <param name="sources">Each gives the names of what the printer complains about: the words of the standard, or those of a brand.</param>
/// <param name="patience">The scan has already failed: whoever waits must soon know it.</param>
internal sealed class FeederDiagnosis(IReadOnlyList<Func<CancellationToken, Task<IReadOnlyList<string>>>> sources, TimeSpan? patience = null)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>The one that must be dealt with first comes first.</summary>
    private static readonly (string Alert, ScanError Error)[] Meanings =
    [
        ("scannerAdfJam", ScanError.FeederJam),
        ("scan-media-path-jam", ScanError.FeederJam),
        ("scan-media-path-input-jam", ScanError.FeederJam),
        ("scan-media-path-output-jam", ScanError.FeederJam),
        ("scan-media-path-output-feed-error", ScanError.FeederJam),
        ("scannerAdfDoorOpen", ScanError.FeederOpen),
        ("scannerAdfMispick", ScanError.FeederMisfeed),
        ("scan-media-path-input-feed-error", ScanError.FeederMisfeed),
        ("scan-media-path-pick-roller-failure", ScanError.FeederMisfeed),
    ];

    /// <summary>The same error when nothing more is known.</summary>
    /// <exception cref="OperationCanceledException">The user has stopped the scan meanwhile.</exception>
    public async Task<ScanException> ExplainAsync(ScanException error, CancellationToken cancellationToken)
    {
        if (!IsVague(error)) return error;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(patience ?? Patience);
        var told = (await Task.WhenAll(sources.Select(s => AskAsync(s, deadline.Token, cancellationToken)))).SelectMany(w => w).ToHashSet();
        return Meanings.FirstOrDefault(m => told.Contains(m.Alert)) is { Alert: { } alert } meaning
            ? new(meaning.Error, error) { Code = error.Code is { } code ? $"{alert} ({code})" : alert } : error;
    }

    /// <summary>A source that is too slow must not lose what the others said.</summary>
    private static async Task<IReadOnlyList<string>> AskAsync(
        Func<CancellationToken, Task<IReadOnlyList<string>>> source, CancellationToken deadline, CancellationToken user)
    {
        try
        {
            return await source(deadline);
        }
        catch (OperationCanceledException) when (!user.IsCancellationRequested)
        {
            return [];
        }
    }

    /// <summary>
    /// An alert may be older than this scan: it must not hide an error that already names its cause.
    /// "Conflict" is what a scanner answers to settings it refuses, but also to a feeder that is not ready.
    /// </summary>
    private static bool IsVague(ScanException error) => error.Error switch
    {
        ScanError.NotStarted or ScanError.Failed or ScanError.SheetsLeft or ScanError.ContactLost => true,
        ScanError.SettingsRefused => error.Code == "HTTP 409",
        _ => false,
    };
}
