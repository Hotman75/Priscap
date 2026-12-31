using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Opens what the user chooses. The interface only ever knows the name of a file, not its folder.</summary>
public sealed class DocumentsService : IDisposable
{
    /// <summary>The interface asks for what was dropped at once: more than a few waiting means that nobody will.</summary>
    private const int MostWaiting = 8;

    /// <summary>Far more than anybody prints in one go, and still few enough to keep open together.</summary>
    internal const int MostJoined = 50;

    private readonly IFilePicker _picker;
    private readonly WaitingPaths _dropped = new(MostWaiting), _locked = new(MostWaiting), _received = new(MostJoined);

    private readonly ReceivedDocuments _fromPhone;
    private readonly PrivateFolder _copies;
    private readonly SystemPictureOpener _systemPictures;

    /// <param name="folder">Of its own: the copies of the pictures that only the system can read.</param>
    internal DocumentsService(IFilePicker picker, IPictureConverter pictures, string folder, Action<Exception> report, TimeProvider? time = null)
    {
        _fromPhone = new(time ?? TimeProvider.System);
        Shelf.Removed += _fromPhone.Closed;
        Shelf.Derived += (source, id) => _fromPhone.Joined([source], id, Shelf);
        _picker = picker;
        _copies = new(folder, report);
        _systemPictures = new(pictures, _copies);
    }

    internal DocumentShelf Shelf { get; } = new();

    /// <summary>Whether a file of the phone is open, or about to be: it would be lost if the app closed.</summary>
    internal bool HoldsReceived => _fromPhone.HasAny;

    /// <summary>To call when files are dropped on the window, before the interface asks for them.</summary>
    /// <param name="token">Chosen by the interface.</param>
    public void Drop(string token, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count > 0) _dropped.Put(token, paths[0]);
    }

    /// <summary>For a file that the phone sent. It opens like a dropped one.</summary>
    /// <returns>Its token.</returns>
    internal string Offer(string path)
    {
        _fromPhone.Expect(path);
        return _received.Put(path);
    }

    internal async Task<DocumentChoice> ChooseAsync(CancellationToken cancellationToken) =>
        await _picker.PickAsync(cancellationToken) is { } path
            ? await OpenAsync(path, null, cancellationToken)
            : new(DocumentChoiceStatus.Canceled, null, null, "");

    internal Task<DocumentChoice> OpenDroppedAsync(string token, CancellationToken cancellationToken) =>
        OpenAsync(_dropped.Take(token) ?? _received.Take(token) ?? throw new BridgeException(BridgeErrorCodes.DocumentUnreadable), null, cancellationToken);

    internal async Task<DocumentChoice> UnlockAsync(string lockedId, string password, CancellationToken cancellationToken)
    {
        var path = _locked.Find(lockedId) ?? throw new BridgeException(BridgeErrorCodes.DocumentGone);
        var choice = await OpenAsync(path, password, cancellationToken);
        _locked.Take(lockedId);
        return choice;
    }

    /// <summary>Prints several documents in one go. The new one does not need the others to stay open.</summary>
    /// <exception cref="BridgeException">One of them is no longer there, or cannot be joined.</exception>
    internal OpenedDocument Join(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        if (ids.Count is < 2 or > MostJoined) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        var parts = new List<DocumentLoan>(ids.Count);
        try
        {
            foreach (var id in ids) parts.Add(Shelf.Borrow(id));
            if (parts.Any(p => p.Document is JoinedDocument)) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
            var isIncomplete = parts.Any(p => p.Document is { PageCount: > 0 } d && d.IsIncomplete(0));
            var name = $"{parts[0].Name} + {parts.Count - 1}";
            var joined = new JoinedDocument([.. parts]);
            var (pages, isSigned) = (joined.PageCount, joined.IsSigned);
            parts.Clear();
            var together = Shelve(name, joined, cancellationToken);
            _fromPhone.Joined(ids, together, Shelf);
            return new(together, name, pages, isIncomplete, isSigned);
        }
        catch (DocumentException ex)
        {
            throw new BridgeException(DocumentFailures.CodeOf(ex.Error));
        }
        finally
        {
            parts.ForEach(p => p.Dispose());
        }
    }

    internal void Close(string id) => Shelf.Remove(id);

    /// <summary>The interface started again and has forgotten everything. A document being printed stays open.</summary>
    internal void CloseAll()
    {
        _dropped.Clear();
        _received.Clear();
        _locked.Clear();
        _fromPhone.Clear();
        Shelf.Clear();
    }

    public void Dispose()
    {
        Shelf.Dispose();
        _copies.Dispose();
    }

    private string Shelve(string name, IOpenDocument document, CancellationToken cancellationToken)
    {
        var id = Shelf.Add(name, document);
        // Nobody waits for it any more, thus nobody would close it. Looked at once it is on the shelf: whoever gives up later clears the shelf.
        if (!cancellationToken.IsCancellationRequested) return id;
        Shelf.Remove(id);
        throw new OperationCanceledException(cancellationToken);
    }

    private IOpenDocument Open(string path, string? password, CancellationToken cancellationToken)
    {
        try
        {
            return DocumentOpener.Open(path, password, cancellationToken);
        }
        catch (DocumentException ex) when (ex.Error == DocumentError.UnsupportedFormat)
        {
            if (_systemPictures.TryOpen(path, cancellationToken) is { } picture) return picture;
            throw;
        }
    }

    private async Task<DocumentChoice> OpenAsync(string path, string? password, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(path);
        try
        {
            var document = await Task.Run(() => Open(path, password, cancellationToken), cancellationToken);
            var (pages, isSigned) = (document.PageCount, document.IsSigned);
            var isIncomplete = pages > 0 && document.IsIncomplete(0);
            var id = Shelve(name, document, cancellationToken);
            _fromPhone.Opened(path, id, Shelf);
            return new(DocumentChoiceStatus.Opened, new(id, name, pages, isIncomplete, isSigned), null, name);
        }
        catch (DocumentException ex) when (ex.Error == DocumentError.PasswordRequired)
        {
            _fromPhone.WaitLonger(path);
            return new(DocumentChoiceStatus.Locked, null, _locked.Put(path), name);
        }
        catch (DocumentException ex)
        {
            // A wrong password can be typed again.
            if (ex.Error == DocumentError.WrongPassword) _fromPhone.WaitLonger(path);
            else _fromPhone.GiveUp(path);
            // Without the cause: it may hold the path.
            throw new BridgeException(DocumentFailures.CodeOf(ex.Error));
        }
    }
}
