using System.Security.Cryptography;
using System.Text;

namespace PrinterApp.WindowsShell;

/// <summary>
/// One program per data folder: two of them would overwrite each other's settings.
/// Opening the app again brings the first window forward.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _signal;
    private RegisteredWaitHandle? _waiting;

    public bool IsFirst { get; }

    public SingleInstance(string dataFolder)
    {
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataFolder.ToUpperInvariant())));
        // Windows removes the event with the last program that holds it, even after a crash.
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{id}", out var created);
        IsFirst = created;
    }

    public void ShowFirst() => _signal.Set();

    /// <param name="action">Called from another thread.</param>
    public void WhenAsked(Action action) =>
        _waiting = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _waiting?.Unregister(null);
        _signal.Dispose();
    }
}
