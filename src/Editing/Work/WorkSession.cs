using System.Collections.Immutable;

namespace PrinterApp.Editing.Work;

/// <summary>
/// The files of an open document, shared by the document and by whatever still draws it: closing a document
/// while it prints must not cost a page. The last one to let go erases everything.
/// </summary>
internal sealed class WorkSession(WorkFolder folder, ImmutableArray<WorkSource> sources)
{
    private readonly Lock _gate = new();
    private ImmutableArray<WorkSource> _sources = sources;
    private int _holders = 1;

    public WorkFolder Folder { get; } = folder;

    public ImmutableArray<WorkSource> Sources
    {
        get { lock (_gate) return _sources; }
    }

    /// <returns>The place of the source.</returns>
    public int Add(WorkSource source)
    {
        lock (_gate)
        {
            _sources = _sources.Add(source);
            return _sources.Length - 1;
        }
    }

    /// <exception cref="ObjectDisposedException">Everything is erased already.</exception>
    public void Hold()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_holders == 0, this);
            _holders++;
        }
    }

    public void Release()
    {
        lock (_gate)
        {
            if (--_holders > 0) return;
        }
        foreach (var source in _sources) source.Dispose();
        Folder.Erase();
    }
}
