using System.Globalization;
using PrinterApp.Storage.Files;

namespace PrinterApp.Editing.Work;

/// <summary>
/// The private folder of one document. It is held as long as the document is open: Windows lets go of it when
/// the app is stopped, whatever the way, and this is how an unfinished document is told from an open one.
/// </summary>
internal sealed class WorkFolder : IDisposable
{
    private const string LockName = "in-use";
    private const string ManifestName = "document.json";
    private const string PageExtension = ".page";

    private readonly FileStream _lock;
    private readonly Action<Exception> _report;
    private readonly VersionedJsonFile<WorkManifest> _manifest;
    private int _lastNumber;

    private WorkFolder(string path, FileStream held, Action<Exception> report)
    {
        (Path, _lock, _report) = (path, held, report);
        _manifest = new(PathOf(ManifestName), WorkManifest.Version, report);
        _lastNumber = Directory.EnumerateFiles(path, "*" + PageExtension)
            .Select(f => int.TryParse(System.IO.Path.GetFileNameWithoutExtension(f), CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty().Max();
    }

    public string Path { get; }

    public bool HasPages => _lastNumber > 0;

    /// <summary>A list of pages is there, readable or not, or was set aside. Erasing begins with it.</summary>
    public bool HasManifest => Directory.EnumerateFiles(Path, ManifestName + "*").Any(f => !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));

    /// <summary>What was written last, whatever it is.</summary>
    public DateTime LastWriteUtc => Directory.EnumerateFiles(Path).Where(f => System.IO.Path.GetFileName(f) != LockName)
        .Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public static WorkFolder Create(string path, Action<Exception> report)
    {
        // Pages may show anything, an identity card for example: the search of Windows must not read them.
        Directory.CreateDirectory(path).Attributes |= FileAttributes.NotContentIndexed;
        return new(path, Lock(path), report);
    }

    /// <returns>Null when the folder is in use, or gone.</returns>
    public static WorkFolder? TryHold(string path, Action<Exception> report)
    {
        if (!Directory.Exists(path)) return null;
        FileStream? held = null;
        try
        {
            held = Lock(path);
            return new(path, held, report);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            held?.Dispose();
            return null;
        }
    }

    public string PathOf(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>Written down to the disk before it returns: a page that is listed is a page that is there.</summary>
    /// <returns>The path of the file.</returns>
    public string Write(Stream content, CancellationToken cancellation)
    {
        var path = PathOf(Interlocked.Increment(ref _lastNumber).ToString("D4", CultureInfo.InvariantCulture) + PageExtension);
        try
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0);
            var buffer = new byte[256 * 1024];
            for (int read; (read = content.Read(buffer)) > 0;)
            {
                cancellation.ThrowIfCancellationRequested();
                file.Write(buffer, 0, read);
            }
            file.Flush(flushToDisk: true);
            return path;
        }
        catch
        {
            Delete(path);
            throw;
        }
    }

    public void Save(WorkManifest manifest) => _manifest.Write(manifest);

    /// <returns>Null when there is none, or none that can be used.</returns>
    public WorkManifest? Load() => _manifest.Read() is { } manifest && manifest.IsSound() ? manifest : null;

    /// <summary>The next start tries again when a file cannot be deleted.</summary>
    public void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _report(e);
        }
    }

    /// <summary>
    /// Lets go of the folder and deletes it. The list of pages goes first: without it, whatever could not be
    /// deleted is never offered again, only deleted at the next start.
    /// </summary>
    public void Erase()
    {
        Delete(PathOf(ManifestName));
        foreach (var file in Directory.GetFiles(Path)) if (System.IO.Path.GetFileName(file) != LockName) Delete(file);
        _lock.Dispose();
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _report(e);
        }
    }

    /// <summary>Lets go of the folder and leaves it there.</summary>
    public void Dispose() => _lock.Dispose();

    private static FileStream Lock(string path) =>
        new(System.IO.Path.Combine(path, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
}
