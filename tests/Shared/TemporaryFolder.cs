namespace PrinterApp.Tests;

/// <summary>A folder that disappears at the end of the test.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    // Made when it is first asked for: a test process that is killed on purpose must not leave one behind.
    private readonly Lazy<string> _root = new(() => Directory.CreateTempSubdirectory("printer-app-").FullName);

    public string Root => _root.Value;

    public string this[string name] => Path.Combine(Root, name);

    public void Dispose()
    {
        if (_root.IsValueCreated) Directory.Delete(Root, recursive: true);
    }
}
