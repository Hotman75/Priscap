namespace PrinterApp.App.Documents;

/// <summary>A folder that lives as long as the app runs. What a forced stop left there is erased at the next start.</summary>
internal sealed class PrivateFolder : IDisposable
{
    /// <summary>For a file that somebody is still letting go of when the app closes.</summary>
    private const int LastTries = 5;

    private static readonly TimeSpan BetweenTries = TimeSpan.FromMilliseconds(200);

    private readonly Lock _gate = new();
    private readonly string _path;
    private readonly Action<Exception> _report;
    private readonly Action<TimeSpan> _wait;
    private readonly Task _cleaning;
    private bool _isClosed;

    /// <param name="wait">Between two tries. Sleeps when it is not given.</param>
    public PrivateFolder(string root, Action<Exception> report, Action<TimeSpan>? wait = null)
    {
        _report = report;
        _wait = wait ?? Thread.Sleep;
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

    /// <exception cref="OperationCanceledException">The app is closing: what would be written now would stay there.</exception>
    public string PathOf(string name)
    {
        lock (_gate)
        {
            if (_isClosed) throw new OperationCanceledException();
            Directory.CreateDirectory(_path);
        }
        return Path.Combine(_path, name);
    }

    /// <summary>What another program still reads stays until the next start.</summary>
    public void Erase(string folder)
    {
        if (TryErase(folder) is { } failure) _report(WithoutNames(failure));
    }

    /// <summary>What Windows says of a file holds its path, thus the name of a document: not for the journal.</summary>
    public static Exception WithoutNames(Exception ex) =>
        ex is IOException or UnauthorizedAccessException ? new IOException($"A received file could not be handled: {ex.GetType().Name} 0x{ex.HResult:x8}. {ex.StackTrace}") : ex;

    public void Dispose()
    {
        lock (_gate) _isClosed = true;
        _cleaning.Wait(TimeSpan.FromSeconds(1));
        for (var tries = 1; tries < LastTries && TryErase(_path) is not null; tries++) _wait(BetweenTries);
        Erase(_path);
    }

    private static Exception? TryErase(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex;
        }
    }
}
