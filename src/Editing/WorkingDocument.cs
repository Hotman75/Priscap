using System.Collections.Immutable;
using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Work;

namespace PrinterApp.Editing;

/// <summary>
/// A document being put together or edited. Its files are copies, which are erased when it is closed; the
/// originals are never written to. Each change is on the disk before it is shown. Safe to call from several threads.
/// </summary>
/// <remarks>A change that cannot be written throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>, and changes nothing.</remarks>
public sealed class WorkingDocument : IDisposable
{
    private readonly Lock _gate = new();
    private readonly WorkSession _session;
    private readonly TimeProvider _time;
    private readonly EditHistory _history;
    private readonly bool _isKept;
    private int _lastId;
    private ImmutableArray<EditedPage>? _saved;
    private bool _isClosed;

    /// <param name="isKept">Whether the list of the pages is written, so that they can be found again after a crash.</param>
    internal WorkingDocument(string name, WorkSession session, ImmutableArray<EditedPage> pages, TimeProvider time, bool isKept = true)
    {
        (Name, _session, _history, _time, _isKept) = (name, session, new(pages), time, isKept);
        _lastId = pages.Select(p => p.Id).DefaultIfEmpty().Max();
    }

    public string Name { get; }

    public ImmutableArray<EditedPage> Pages
    {
        get { lock (_gate) return _history.Pages; }
    }

    /// <summary>Closing the document would lose nothing: it has no page, or they were saved as they are now.</summary>
    public bool IsSaved
    {
        get { lock (_gate) return HasNothingToLose; }
    }

    /// <summary>Null when there is nothing to undo.</summary>
    public EditKind? NextUndo
    {
        get { lock (_gate) return _history.NextUndo; }
    }

    /// <summary>Null when there is nothing to redo.</summary>
    public EditKind? NextRedo
    {
        get { lock (_gate) return _history.NextRedo; }
    }

    /// <summary>Copies a file, and adds all of its pages.</summary>
    /// <param name="content">Read from where it stands to its end. Left open.</param>
    /// <param name="at">Where the first page goes. At the end when null, or when there are fewer pages by then.</param>
    /// <param name="password">For a protected PDF. Neither kept nor written anywhere.</param>
    /// <param name="mustBeWhole">Refuses a picture whose end is missing.</param>
    /// <returns>The new pages.</returns>
    /// <exception cref="DocumentException">The file cannot be used. The document is unchanged.</exception>
    public IReadOnlyList<EditedPage> Add(
        Stream content, int? at = null, string? password = null, bool mustBeWhole = false, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (at is { } wanted) ArgumentOutOfRangeException.ThrowIfNegative(wanted, nameof(at));
        return Bring(content, password, mustBeWhole, source => Add(source, at), cancellation)!;
    }

    /// <summary>Copies a file among those of the document. It is deleted if there was no use for it.</summary>
    /// <param name="use">Null if it did not use the file.</param>
    private T? Bring<T>(Stream content, string? password, bool mustBeWhole, Func<WorkSource, T?> use, CancellationToken cancellation) where T : class
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            _session.Hold();
        }
        try
        {
            var path = _session.Folder.Write(content, cancellation);
            WorkSource? source = null;
            try
            {
                source = Open(path, password, mustBeWhole, cancellation);
                if (use(source) is { } result) return result;
                source.Dispose();
                _session.Folder.Delete(path);
                return null;
            }
            catch
            {
                source?.Dispose();
                _session.Folder.Delete(path);
                throw;
            }
        }
        finally
        {
            _session.Release();
        }
    }

    public void Undo()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            if (_history.Previous is not { } pages) return;
            Save(_session.Sources, pages);
            _history.Undo();
        }
    }

    public void Redo()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            if (_history.Following is not { } pages) return;
            Save(_session.Sources, pages);
            _history.Redo();
        }
    }

    /// <summary>To draw, print or export the pages as they are now. It stays usable when this document is closed.</summary>
    public IOpenDocument Open()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            return new EditedDocument(_session, _history.Pages);
        }
    }

    /// <summary>The same with some of the pages only, in the order of the document: to save them apart. Those which are gone are left out.</summary>
    /// <param name="pages">By their identifiers.</param>
    public IOpenDocument Open(IReadOnlySet<int> pages)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            return new EditedDocument(_session, _history.Pages.Where(p => pages.Contains(p.Id)));
        }
    }

    /// <summary>To look at pages of this document in another way than they are kept, for example before they were cropped.</summary>
    /// <param name="pages">Taken from <see cref="Pages"/>, now or earlier, with any geometry.</param>
    public IOpenDocument Open(IEnumerable<EditedPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            return new EditedDocument(_session, pages);
        }
    }

    /// <summary>To call once these pages are safe in a file of the user: should the app stop, they are not offered again.</summary>
    /// <param name="pages">Those that were written, which may no longer be the current ones.</param>
    public void MarkSaved(ImmutableArray<EditedPage> pages)
    {
        lock (_gate)
        {
            if (_isClosed) return;
            _saved = pages;
            // The next change writes the list again.
            if (HasNothingToLose) _session.Folder.Forget();
        }
    }

    /// <summary>Closes the document when the app stops. What was not saved stays, to be offered at the next start.</summary>
    public void Leave()
    {
        lock (_gate)
        {
            if (_isClosed) return;
            _isClosed = true;
            if (HasNothingToLose) _session.Folder.Forget();
            else _session.Keep();
        }
        _session.Release();
    }

    /// <summary>Closes the document and erases its files, as soon as nothing draws it any more.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_isClosed) return;
            _isClosed = true;
            // What still draws it keeps the pages. Should the app stop meanwhile, a closed document must not come back.
            _session.Folder.Forget();
        }
        _session.Release();
    }

    private bool HasNothingToLose => _history.Pages.IsEmpty || (_saved is { } saved && saved.SequenceEqual(_history.Pages));

    /// <summary>One step to undo. Nothing happens when the pages come back as they were.</summary>
    internal void Edit(EditKind kind, Func<ImmutableArray<EditedPage>, ImmutableArray<EditedPage>> change)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            var pages = change(_history.Pages);
            if (pages.SequenceEqual(_history.Pages)) return;
            Save(_session.Sources, pages);
            _history.Do(kind, pages);
        }
    }

    private static WorkSource Open(string path, string? password, bool mustBeWhole, CancellationToken cancellation)
    {
        var (document, isProtected) = OpenFile(path, password, cancellation);
        try
        {
            if (document.PageCount == 0) throw new DocumentException(DocumentError.Empty);
            if (mustBeWhole && Enumerable.Range(0, document.PageCount).Any(document.IsIncomplete)) throw new DocumentException(DocumentError.Damaged);
            return new(path, isProtected, [.. Enumerable.Range(0, document.PageCount).Select(document.GetPageSize)], document);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    /// <summary>Without the password first: a file that does without it can be found again without asking.</summary>
    private static (IOpenDocument Document, bool IsProtected) OpenFile(string path, string? password, CancellationToken cancellation)
    {
        try
        {
            return (DocumentOpener.Open(path, null, cancellation), false);
        }
        catch (DocumentException e) when (e.Error == DocumentError.PasswordRequired && password is not null)
        {
            return (DocumentOpener.Open(path, password, cancellation), true);
        }
    }

    /// <summary>Lays a picture over a part of a page, as a single step to undo.</summary>
    /// <param name="page">As it was when the picture was made: nothing is done if it has changed since, or is gone.</param>
    /// <param name="picture">The file of a single picture.</param>
    /// <param name="place">Where it goes, on the page as it is shown.</param>
    /// <returns>The page as it is now, or null if nothing was done.</returns>
    public EditedPage? Correct(EditedPage page, Stream picture, PatchPlace place, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(picture);
        return Bring(picture, null, true, source => Lay(source, page, place), cancellation);
    }

    private EditedPage? Lay(WorkSource picture, EditedPage page, PatchPlace place)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            var sources = _session.Sources;
            var index = _history.Pages.IndexOf(page);
            if (index < 0) return null;
            var (shown, fromSource, _) = PagePlacement.Of(sources[page.Source].Sizes[page.SourcePage], page.Geometry);
            if (picture.Sizes.Count != 1 || !Matrix3x2.Invert(fromSource, out var toSource)) throw new DocumentException(DocumentError.Damaged);
            var size = picture.Sizes[0];
            var toShown = new Matrix3x2(
                (float)(place.Width * shown.Width / size.Width), 0, 0, (float)(place.Height * shown.Height / size.Height),
                (float)(place.Left * shown.Width), (float)(place.Top * shown.Height));
            var corrected = page with { Patches = page.Patches.Add(new(sources.Length, toShown * toSource)) };
            var pages = _history.Pages.SetItem(index, corrected);
            Save(sources.Add(picture), pages);
            _session.Add(picture);
            _history.Do(EditKind.Correct, pages);
            return corrected;
        }
    }

    private List<EditedPage> Add(WorkSource source, int? at)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            var sources = _session.Sources;
            List<EditedPage> added = [.. source.Sizes.Select((_, i) => new EditedPage(_lastId + 1 + i, sources.Length, i, PageGeometry.AsIs))];
            var pages = _history.Pages.InsertRange(Math.Min(at ?? int.MaxValue, _history.Pages.Length), added);
            Save(sources.Add(source), pages);
            _session.Add(source);
            _history.Do(EditKind.Add, pages);
            _lastId += added.Count;
            return added;
        }
    }

    private void Save(ImmutableArray<WorkSource> sources, ImmutableArray<EditedPage> pages)
    {
        if (!_isKept) return;
        // Back to what the user has in a file.
        if (_saved is { } saved && saved.SequenceEqual(pages)) _session.Folder.Forget();
        else _session.Folder.Save(new(Name, _time.GetUtcNow(), [.. sources.Select(WorkManifest.Describe)], [.. pages.Select(WorkManifest.Describe)]));
    }
}
