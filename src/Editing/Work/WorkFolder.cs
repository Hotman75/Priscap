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
    private const string OfferName = "offered";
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

    /// <summary>The list of pages is there and could not be read, but may be later.</summary>
    public bool IsUnread => _manifest.IsUnread;

    /// <summary>A link would lead out of here, to files that are not ours to erase.</summary>
    public static bool IsThere(string path) => new DirectoryInfo(path) is { Exists: true, LinkTarget: null } folder && (folder.Attributes & FileAttributes.ReparsePoint) == 0;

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
        if (!IsThere(path)) return null;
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
    public WorkManifest? Load()
    {
        if (_manifest.Read() is not { } manifest) return null;
        if (manifest.IsSound()) return manifest;
        _report(new InvalidDataException("The list of pages makes no sense."));
        return null;
    }

    /// <summary>When the document was first offered after a stop. Written down now when it never was.</summary>
    public DateTimeOffset FirstOffer(DateTimeOffset now)
    {
        try
        {
            // A date to come is that of a clock since corrected.
            if (File.Exists(PathOf(OfferName))
                && DateTimeOffset.TryParse(File.ReadAllText(PathOf(OfferName)), CultureInfo.InvariantCulture, DateTimeStyles.None, out var first)
                && first <= now) return first;
            File.WriteAllText(PathOf(OfferName), now.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _report(e);
        }
        return now;
    }

    /// <summary>The user took it back: the count starts afresh after the next stop.</summary>
    public void ForgetOffer() => Delete(PathOf(OfferName));

    /// <summary>Without its list, whatever is left of the document is never offered again, only deleted at the next start.</summary>
    public void Forget()
    {
        foreach (var file in Directory.GetFiles(Path, ManifestName + "*")) Delete(file);
    }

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
    /// Lets go of the folder and deletes it, the list of pages first.
    /// </summary>
    public void Erase()
    {
        Forget();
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
