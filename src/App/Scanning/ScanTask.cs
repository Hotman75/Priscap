using PrinterApp.App.Work;
using PrinterApp.Editing;
using PrinterApp.Editing.Inspection;
using PrinterApp.Scanning;

namespace PrinterApp.App.Scanning;

/// <summary>One scan, from the scanner to the desk.</summary>
/// <param name="isFromFeeder">Its sheets can stop half way, unlike the glass.</param>
/// <param name="diagnosis">Looks for the cause when the feeder fails without saying why. Null when nobody can tell.</param>
/// <param name="tidies">Whether the pages are straightened, and the photos cut out. A photocopy stays as its original.</param>
internal sealed class ScanTask(IScanner scanner, ScanTicket ticket, Desk desk, string documentName, bool tidies, bool isFromFeeder, FeederDiagnosis? diagnosis, Action<Exception> report) : IDisposable
{
    /// <summary>Looking at a page takes a whole processor for a moment.</summary>
    private readonly SemaphoreSlim _looking = new(2);
    private readonly List<Task<(int Page, PageFindings Found)>> _looks = [];

    /// <param name="added">Told the number of pages that have just come.</param>
    public async Task RunAsync(Action<int> added, CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveAsync(added, cancellationToken);
        }
        catch (ScanException ex) when (isFromFeeder && diagnosis is not null)
        {
            throw await diagnosis.ExplainAsync(ex, cancellationToken);
        }
    }

    private async Task ReceiveAsync(Action<int> added, CancellationToken cancellationToken)
    {
        await foreach (var page in scanner.ScanAsync(ticket, cancellationToken))
        {
            using var file = new MemoryStream(page.Data.ToArray(), writable: false);
            // Not to be given up half way: it has come, thus it stays.
            var pages = desk.Add(documentName, file, mustBeWhole: true, CancellationToken.None);
            added(pages.Count);
            if (tidies) _looks.AddRange(pages.Select(id => Task.Run(() => LookAsync(id), CancellationToken.None)));
        }
    }

    /// <summary>To call when no more pages come, whatever the reason. All the pages change at once, in one step to undo.</summary>
    public async Task TidyAsync(CancellationToken cancellationToken)
    {
        if (_looks.Count == 0) return;
        var findings = await Task.WhenAll(_looks).WaitAsync(cancellationToken);
        desk.Tidy(findings.ToDictionary(f => f.Page, f => f.Found));
    }

    public void Dispose() => scanner.Dispose();

    private async Task<(int, PageFindings)> LookAsync(int id)
    {
        await _looking.WaitAsync();
        try
        {
            var document = desk.Document;
            if (document.Pages.FirstOrDefault(p => p.Id == id) is not { } page) return (id, PageFindings.None);
            // As it came, whatever was done to it since.
            using var alone = document.Open([page with { Geometry = Editing.Pages.PageGeometry.AsIs }]);
            return (id, PageInspector.Inspect(alone, 0, isFromFeeder));
        }
        catch (Exception ex) when (ex is ObjectDisposedException or Bridge.Messaging.BridgeException)
        {
            return (id, PageFindings.None);
        }
        catch (Exception ex)
        {
            // This page stays as it came. The others are still worth straightening.
            report(ex);
            return (id, PageFindings.None);
        }
        finally
        {
            _looking.Release();
        }
    }
}
