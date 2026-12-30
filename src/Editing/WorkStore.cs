using System.Collections.Immutable;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Work;

namespace PrinterApp.Editing;

/// <summary>Where the documents being edited keep their files, each in its own folder.</summary>
/// <param name="root">Private to the user: anything may be on the pages.</param>
/// <param name="report">Told what could not be read or deleted.</param>
public sealed class WorkStore(string root, TimeProvider time, Action<Exception> report)
{
    /// <summary>
    /// Without an answer, an unfinished document does not lie around longer than that. It counts from the first
    /// time it is offered: nothing is erased that the user had no chance to see.
    /// </summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(7);

    private readonly Lock _gate = new();

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public WorkingDocument Create(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate) return new(name, new(WorkFolder.Create(PathOf(Guid.NewGuid().ToString("N")), report), []), [], time);
    }

    /// <summary>Starts from the pages of a document that is already open, without copying its file. It is not kept: it is never among the unfinished ones.</summary>
    /// <param name="lent">Belongs to the new document from now on, unless this throws.</param>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public WorkingDocument Create(string name, IOpenDocument lent)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(lent);
        var sizes = Enumerable.Range(0, lent.PageCount).Select(lent.GetPageSize).ToArray();
        var source = new WorkSource("", Enumerable.Range(0, lent.PageCount).Any(lent.IsProtected), sizes, lent);
        ImmutableArray<EditedPage> pages = [.. sizes.Select((_, i) => new EditedPage(i + 1, 0, i, PageGeometry.AsIs))];
        lock (_gate) return new(name, new(WorkFolder.Create(PathOf(Guid.NewGuid().ToString("N")), report), [source]), pages, time, isKept: false);
    }

    /// <summary>What the last runs left behind, the latest first. What is too old, or of no use, is deleted on the way.</summary>
    public IReadOnlyList<UnfinishedDocument> FindUnfinished()
    {
        lock (_gate)
        {
            if (!Directory.Exists(root)) return [];
            return [.. Directory.GetDirectories(root).Where(p => IsIdentifier(Path.GetFileName(p))).Select(Examine).OfType<UnfinishedDocument>().OrderByDescending(d => d.Changed)];
        }
    }

    /// <param name="passwords">Tried in turn on each protected file.</param>
    /// <param name="withoutLocked">Leaves out the pages of the protected files that cannot be opened: a lost password must not cost the others.</param>
    /// <returns>Null when it is no longer there, or cannot be used.</returns>
    /// <exception cref="DocumentException">A password is missing or wrong: the document stays where it is.</exception>
    /// <exception cref="IOException">It is in use or cannot be read for now: it stays where it is.</exception>
    public WorkingDocument? Resume(string id, IReadOnlyList<string>? passwords = null, bool withoutLocked = false)
    {
        lock (_gate)
        {
            if (!IsIdentifier(id) || !WorkFolder.IsThere(PathOf(id))) return null;
            var folder = WorkFolder.TryHold(PathOf(id), report) ?? throw new IOException("The document is in use.");
            List<WorkSource> sources = [];
            try
            {
                if (folder.Load() is { } manifest)
                {
                    var pages = Present(folder, manifest);
                    HashSet<int> locked = [];
                    for (var i = 0; i < manifest.Files.Count; i++)
                    {
                        var file = manifest.Files[i];
                        var path = folder.PathOf(file.Name);
                        IOpenDocument? opened = null;
                        try
                        {
                            // A file whose pages were all removed has nothing to ask.
                            if (file.IsProtected && pages.Any(p => p.Source == i)) opened = Unlock(path, file, passwords ?? []);
                        }
                        catch (DocumentException) when (withoutLocked)
                        {
                            locked.Add(i);
                        }
                        sources.Add(new(path, file.IsProtected, [.. file.Sizes.Select(s => new PageSize(s.Width, s.Height))], opened));
                    }
                    folder.ForgetOffer();
                    return new(manifest.Name, new(folder, [.. sources]), [.. pages.Where(p => !locked.Contains(p.Source))], time);
                }
                if (folder.IsUnread) throw new IOException("The list of pages cannot be read for now.");
            }
            catch
            {
                sources.ForEach(s => s.Dispose());
                folder.Dispose();
                throw;
            }
            folder.Dispose();
            return null;
        }
    }

    public void Discard(string id)
    {
        lock (_gate)
            if (IsIdentifier(id)) WorkFolder.TryHold(PathOf(id), report)?.Erase();
    }

    private UnfinishedDocument? Examine(string path)
    {
        if (WorkFolder.TryHold(path, report) is not { } folder) return null;
        var isOfUse = true;
        try
        {
            if (folder.Load() is { } manifest)
            {
                var pages = Present(folder, manifest);
                isOfUse = pages.Length > 0 && !WasOfferedTooLongAgo(folder);
                return isOfUse ? new(Path.GetFileName(path), manifest.Name, pages.Length, manifest.Changed, pages.Any(p => manifest.Files[p.Source].IsProtected)) : null;
            }
            // Pages whose list is damaged cannot be offered. They are not thrown away at once, though.
            isOfUse = folder.IsUnread || (folder.HasPages && folder.HasManifest && !WasOfferedTooLongAgo(folder));
            return null;
        }
        finally
        {
            if (isOfUse) folder.Dispose();
            else folder.Erase();
        }
    }

    /// <summary>Someone may have cleaned the folder by hand: what is left is still worth it.</summary>
    private static ImmutableArray<EditedPage> Present(WorkFolder folder, WorkManifest manifest)
    {
        var isThere = manifest.Files.Select(f => File.Exists(folder.PathOf(f.Name))).ToArray();
        // A page without one of its corrections is still the user's page.
        return [.. manifest.ReadPages().Where(p => isThere[p.Source]).Select(p => p with { Patches = p.Patches.RemoveAll(patch => !isThere[patch.Source]) })];
    }

    private static IOpenDocument Unlock(string path, WorkManifest.File file, IReadOnlyList<string> passwords)
    {
        foreach (var password in passwords)
        {
            try
            {
                var document = DocumentOpener.Open(path, password);
                if (document.PageCount == file.Sizes.Count) return document;
                document.Dispose();
                throw new DocumentException(DocumentError.Damaged);
            }
            catch (DocumentException e) when (e.Error is DocumentError.WrongPassword or DocumentError.PasswordRequired)
            {
                // Perhaps the next one.
            }
        }
        throw new DocumentException(passwords.Count == 0 ? DocumentError.PasswordRequired : DocumentError.WrongPassword);
    }

    private bool WasOfferedTooLongAgo(WorkFolder folder)
    {
        var now = time.GetUtcNow();
        return now - folder.FirstOffer(now) > Kept;
    }

    /// <summary>Anything else in there is not ours, and is left alone.</summary>
    private static bool IsIdentifier(string id) => Guid.TryParseExact(id, "N", out _);

    private string PathOf(string id) => Path.Combine(root, id);
}
