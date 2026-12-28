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
    /// <summary>Without an answer, an unfinished document does not lie around longer than that.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(7);

    private readonly Lock _gate = new();

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public WorkingDocument Create(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate) return new(name, new(WorkFolder.Create(PathOf(Guid.NewGuid().ToString("N")), report), []), [], time);
    }

    /// <summary>What the last runs left behind, the latest first. What is too old, or of no use, is deleted on the way.</summary>
    public IReadOnlyList<UnfinishedDocument> FindUnfinished()
    {
        lock (_gate)
        {
            if (!Directory.Exists(root)) return [];
            return [.. Directory.GetDirectories(root).Select(Examine).OfType<UnfinishedDocument>().OrderByDescending(d => d.Changed)];
        }
    }

    /// <param name="passwords">Tried in turn on each protected file.</param>
    /// <returns>Null when it is no longer there.</returns>
    /// <exception cref="DocumentException">A password is missing or wrong: the document stays where it is.</exception>
    public WorkingDocument? Resume(string id, IReadOnlyList<string>? passwords = null)
    {
        lock (_gate)
        {
            if (Hold(id) is not { } folder) return null;
            List<WorkSource> sources = [];
            try
            {
                if (folder.Load() is { } manifest)
                {
                    foreach (var file in manifest.Files) sources.Add(Open(folder.PathOf(file.Name), file, passwords ?? []));
                    return new(manifest.Name, new(folder, [.. sources]), Present(folder, manifest), time);
                }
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
        lock (_gate) Hold(id)?.Erase();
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
                isOfUse = pages.Length > 0 && !IsTooOld(manifest.Changed);
                return isOfUse ? new(Path.GetFileName(path), manifest.Name, pages.Length, manifest.Changed, manifest.Files.Any(f => f.IsProtected)) : null;
            }
            // Pages whose list is damaged cannot be offered. They are not thrown away at once, though.
            isOfUse = folder.HasPages && folder.HasManifest && !IsTooOld(folder.LastWriteUtc);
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
        return [.. manifest.ReadPages().Where(p => isThere[p.Source])];
    }

    private static WorkSource Open(string path, WorkManifest.File file, IReadOnlyList<string> passwords)
    {
        IReadOnlyList<PageSize> sizes = [.. file.Sizes.Select(s => new PageSize(s.Width, s.Height))];
        return new(path, file.IsProtected, sizes, file.IsProtected && File.Exists(path) ? Unlock(path, passwords) : null);
    }

    private static IOpenDocument Unlock(string path, IReadOnlyList<string> passwords)
    {
        foreach (var password in passwords)
        {
            try
            {
                return DocumentOpener.Open(path, password);
            }
            catch (DocumentException e) when (e.Error == DocumentError.WrongPassword)
            {
                // Perhaps the next one.
            }
        }
        throw new DocumentException(passwords.Count == 0 ? DocumentError.PasswordRequired : DocumentError.WrongPassword);
    }

    private bool IsTooOld(DateTimeOffset changed) => time.GetUtcNow() - changed > Kept;

    private WorkFolder? Hold(string id) => Guid.TryParseExact(id, "N", out _) ? WorkFolder.TryHold(PathOf(id), report) : null;

    private string PathOf(string id) => Path.Combine(root, id);
}
