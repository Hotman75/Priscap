using PrinterApp.Documents;

namespace PrinterApp.Editing.Work;

/// <summary>
/// One file of a document, opened when a page of it is first needed: finding fifty pages again after a crash
/// must not decode them all.
/// </summary>
internal sealed class WorkSource(string path, bool isProtected, IReadOnlyList<PageSize> sizes, IOpenDocument? opened) : IDisposable
{
    private readonly Lock _gate = new();
    private IOpenDocument? _document = opened;
    private bool _isClosed;

    public string Name { get; } = Path.GetFileName(path);

    public bool IsProtected { get; } = isProtected;

    public IReadOnlyList<PageSize> Sizes { get; } = sizes;

    /// <exception cref="DocumentException"/>
    public IOpenDocument Open()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            if (_document is not null) return _document;
            var document = DocumentOpener.Open(path);
            if (document.PageCount == Sizes.Count) return _document = document;
            document.Dispose();
            throw new DocumentException(DocumentError.Damaged);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _isClosed = true;
            _document?.Dispose();
            _document = null;
        }
    }
}
