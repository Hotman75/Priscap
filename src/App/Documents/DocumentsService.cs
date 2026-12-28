using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Opens what the user chooses. The interface only ever knows the name of a file, not its folder.</summary>
public sealed class DocumentsService : IDisposable
{
    /// <summary>The interface asks for what was dropped at once: more than a few waiting means that nobody will.</summary>
    private const int MostWaiting = 8;

    private readonly IFilePicker _picker;
    private readonly WaitingPaths _dropped = new(MostWaiting), _locked = new(MostWaiting);

    internal DocumentsService(IFilePicker picker) => _picker = picker;

    internal DocumentShelf Shelf { get; } = new();

    /// <summary>To call when files are dropped on the window, before the interface asks for them.</summary>
    /// <param name="token">Chosen by the interface.</param>
    public void Drop(string token, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count > 0) _dropped.Put(token, paths[0]);
    }

    internal async Task<DocumentChoice> ChooseAsync(CancellationToken cancellationToken) =>
        await _picker.PickAsync(cancellationToken) is { } path
            ? await OpenAsync(path, null, cancellationToken)
            : new(DocumentChoiceStatus.Canceled, null, null, "");

    internal Task<DocumentChoice> OpenDroppedAsync(string token, CancellationToken cancellationToken) =>
        OpenAsync(_dropped.Take(token) ?? throw new BridgeException(BridgeErrorCodes.DocumentUnreadable), null, cancellationToken);

    internal async Task<DocumentChoice> UnlockAsync(string lockedId, string password, CancellationToken cancellationToken)
    {
        var path = _locked.Find(lockedId) ?? throw new BridgeException(BridgeErrorCodes.DocumentGone);
        var choice = await OpenAsync(path, password, cancellationToken);
        _locked.Take(lockedId);
        return choice;
    }

    internal void Close(string id) => Shelf.Remove(id);

    /// <summary>The interface started again and has forgotten everything. A document being printed stays open.</summary>
    internal void CloseAll()
    {
        _dropped.Clear();
        _locked.Clear();
        Shelf.Clear();
    }

    public void Dispose() => Shelf.Dispose();

    private async Task<DocumentChoice> OpenAsync(string path, string? password, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(path);
        try
        {
            var document = await Task.Run(() => DocumentOpener.Open(path, password, cancellationToken), cancellationToken);
            var pages = document.PageCount;
            var isIncomplete = pages > 0 && document.IsIncomplete(0);
            var id = Shelf.Add(name, document);
            // Nobody waits for it any more, thus nobody would close it. Looked at once it is on the shelf: whoever gives up later clears the shelf.
            if (cancellationToken.IsCancellationRequested)
            {
                Shelf.Remove(id);
                throw new OperationCanceledException(cancellationToken);
            }
            return new(DocumentChoiceStatus.Opened, new(id, name, pages, isIncomplete), null, name);
        }
        catch (DocumentException ex) when (ex.Error == DocumentError.PasswordRequired)
        {
            return new(DocumentChoiceStatus.Locked, null, _locked.Put(path), name);
        }
        catch (DocumentException ex)
        {
            // Without the cause: it may hold the path.
            throw new BridgeException(DocumentFailures.CodeOf(ex.Error));
        }
    }
}
