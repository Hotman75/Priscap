namespace PrinterApp.App.Hosting;

/// <summary>Several things held together, and let go together.</summary>
internal sealed class Holds : IDisposable
{
    private readonly List<IDisposable> _held = [];

    /// <returns>False when there is nothing to hold.</returns>
    public bool Add(IDisposable? hold)
    {
        if (hold is null) return false;
        _held.Add(hold);
        return true;
    }

    public void Dispose()
    {
        foreach (var hold in _held) hold.Dispose();
        _held.Clear();
    }
}
