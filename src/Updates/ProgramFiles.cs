using System.IO.Compression;
using System.Security.Cryptography;

namespace PrinterApp.Updates;

/// <summary>
/// Replaces the program by the one of a package. The new files are first written next to the old ones, while
/// the program runs; they take their place at the very end. Windows lets a running program be renamed.
/// </summary>
/// <param name="folder">Where the program is. Only the files that the package holds are touched.</param>
/// <param name="programName">What the program is called here, when it may not be the name it has in the package.</param>
/// <param name="neverAdded">A file of the package that only replaces its own earlier self: where it is missing, it stays missing.</param>
public sealed class ProgramFiles(string folder, string? programName = null, string? neverAdded = null)
{
    private const string New = ".update-new", Old = ".update-old";

    private readonly List<string> _replaced = [];

    /// <summary>Writes the new files next to the current ones, which stay in use.</summary>
    /// <exception cref="InvalidDataException">The package does not hold what is expected.</exception>
    public void Prepare(string package)
    {
        Discard();
        try
        {
            using var archive = ZipFile.OpenRead(package);
            var files = archive.Entries.Where(e => e.Name.Length > 0).ToList();
            if (files.Count(IsProgram) != 1) throw new InvalidDataException("The package does not hold one program.");
            foreach (var file in files)
            {
                // Everything is in one folder, named after the version.
                if (file.FullName.Split('/', '\\').Length != 2 || file.Name != Path.GetFileName(file.Name))
                    throw new InvalidDataException($"Unexpected file in the package: {file.FullName}");
                if (string.Equals(file.Name, neverAdded, StringComparison.OrdinalIgnoreCase) && !File.Exists(Path.Combine(folder, file.Name))) continue;
                var target = Path.Combine(folder, IsProgram(file) ? programName ?? file.Name : file.Name);
                Extract(file, target + New);
                // What does not change is never missing, not even for an instant.
                if (AreSame(target, target + New)) File.Delete(target + New);
            }
        }
        catch
        {
            Discard();
            throw;
        }
    }

    /// <summary>Gives up what was prepared.</summary>
    public void Discard() => Delete(New);

    /// <summary>Puts the prepared files in place, or leaves everything as it was. Nothing of the program may run afterwards but its end.</summary>
    /// <returns>False when the current version stays.</returns>
    public bool TryApply()
    {
        // Left by an earlier replacement, they must not be put back instead of the current files.
        CleanUpOld();
        _replaced.Clear();
        try
        {
            // The program goes last: until then, the current one still starts.
            foreach (var prepared in Directory.GetFiles(folder, "*" + New).OrderBy(f => f.EndsWith(".exe" + New, StringComparison.OrdinalIgnoreCase)))
            {
                var target = prepared[..^New.Length];
                if (File.Exists(target)) File.Move(target, target + Old, overwrite: true);
                _replaced.Add(target);
                File.Move(prepared, target);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            PutBack();
            return false;
        }
    }

    /// <summary>Goes back to the files that <see cref="TryApply"/> replaced.</summary>
    public void PutBack()
    {
        // An antivirus may still be reading what it just refused.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (attempt > 0) Thread.Sleep(200);
            _replaced.RemoveAll(TryPutBack);
            if (_replaced.Count == 0) return;
        }
    }

    /// <summary>To call before anything else at the start: the computer may have stopped between the leaving of a file and the arrival of its successor.</summary>
    public void Repair()
    {
        foreach (var old in Directory.GetFiles(folder, "*" + Old))
        {
            var target = old[..^Old.Length];
            if (!File.Exists(target)) TryPutBack(target);
        }
    }

    /// <summary>To call at the start: the replaced files could not be deleted while the previous version ran.</summary>
    public void CleanUp()
    {
        CleanUpOld();
        Delete(New);
    }

    private static bool IsProgram(ZipArchiveEntry file) => file.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private static bool TryPutBack(string target)
    {
        try
        {
            if (File.Exists(target + Old)) File.Move(target + Old, target, overwrite: true);
            // It came with the new version.
            else File.Delete(target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The others still have to be put back.
            return false;
        }
    }

    /// <summary>On the disk for good before it takes the place of anything.</summary>
    private static void Extract(ZipArchiveEntry file, string path)
    {
        using var from = file.Open();
        using var to = new FileStream(path, FileMode.Create, FileAccess.Write);
        from.CopyTo(to);
        to.Flush(flushToDisk: true);
    }

    private static bool AreSame(string current, string prepared)
    {
        if (!File.Exists(current) || new FileInfo(current).Length != new FileInfo(prepared).Length) return false;
        using FileStream one = File.OpenRead(current), other = File.OpenRead(prepared);
        return SHA256.HashData(one).AsSpan().SequenceEqual(SHA256.HashData(other));
    }

    private void CleanUpOld()
    {
        Repair();
        Delete(Old, mayDelete: file => File.Exists(file[..^Old.Length]));
    }

    private void Delete(string extension, Func<string, bool>? mayDelete = null)
    {
        foreach (var file in Directory.GetFiles(folder, "*" + extension))
        {
            // The only copy left.
            if (mayDelete?.Invoke(file) == false) continue;
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Still held by the previous version while it ends: the next start will do it.
            }
        }
    }
}
