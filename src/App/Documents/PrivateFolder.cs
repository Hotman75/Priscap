namespace PrinterApp.App.Documents;

/// <summary>A folder that lives as long as the app runs. What a forced stop left there is erased at the next start.</summary>
internal sealed class PrivateFolder : IDisposable
{
    private readonly string _path;
    private readonly Action<Exception> _report;
    private readonly Task _cleaning;

    public PrivateFolder(string root, Action<Exception> report)
    {
        _report = report;
        _path = Path.Combine(root, Guid.NewGuid().ToString("N"));
        // Listed before anything of this run is there.
        string[] left = [];
        try
        {
            if (Directory.Exists(root)) left = Directory.GetDirectories(root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
        }
        _cleaning = Task.Run(() => Array.ForEach(left, Erase));
    }

    public string PathOf(string name)
    {
        Directory.CreateDirectory(_path);
        return Path.Combine(_path, name);
    }

    /// <summary>What another program still reads stays until the next start.</summary>
    public void Erase(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(WithoutNames(ex));
        }
    }

    /// <summary>What Windows says of a file holds its path, thus the name of a document: not for the journal.</summary>
    public static Exception WithoutNames(Exception ex) =>
        ex is IOException or UnauthorizedAccessException ? new IOException($"A received file could not be handled: {ex.GetType().Name} 0x{ex.HResult:x8}. {ex.StackTrace}") : ex;

    public void Dispose()
    {
        _cleaning.Wait(TimeSpan.FromSeconds(1));
        Erase(_path);
    }
}
