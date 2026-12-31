namespace PrinterApp.App.Documents;

/// <summary>
/// Knows which documents came from the phone. Their files go with the app: unlike a document of the computer,
/// nobody can open them again once it has closed.
/// </summary>
internal sealed class ReceivedDocuments(TimeProvider time)
{
    /// <summary>Long enough to type a password. Nobody tells when the user gives up: nothing may wait for it forever.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, long> _waiting = [];
    private readonly HashSet<string> _open = [];

    /// <summary>Whether closing the app now would lose something.</summary>
    public bool HasAny
    {
        get
        {
            lock (_gate) return _open.Count > 0 || _waiting.Values.Any(since => time.GetElapsedTime(since) < Patience);
        }
    }

    /// <summary>For a file that is about to be opened.</summary>
    public void Expect(string path)
    {
        lock (_gate) _waiting[path] = time.GetTimestamp();
    }

    /// <summary>For a file that asks for its password: the time to type it starts now.</summary>
    public void WaitLonger(string path)
    {
        lock (_gate)
        {
            if (_waiting.ContainsKey(path)) _waiting[path] = time.GetTimestamp();
        }
    }

    /// <summary>For a file that cannot be opened.</summary>
    public void GiveUp(string path)
    {
        lock (_gate) _waiting.Remove(path);
    }

    /// <summary>Does nothing for a file that did not come from the phone.</summary>
    public void Opened(string path, string id, DocumentShelf shelf)
    {
        lock (_gate)
        {
            if (_waiting.Remove(path)) Follow(id, shelf);
        }
    }

    /// <summary>What is made of a received document is as precious as the document itself.</summary>
    public void Joined(IEnumerable<string> parts, string id, DocumentShelf shelf)
    {
        lock (_gate)
        {
            if (parts.Any(_open.Contains)) Follow(id, shelf);
        }
    }

    public void Closed(string id)
    {
        lock (_gate) _open.Remove(id);
    }

    public void Clear()
    {
        lock (_gate) _waiting.Clear();
    }

    /// <summary>It may have left the shelf in the meantime, and nobody would say so again.</summary>
    private void Follow(string id, DocumentShelf shelf)
    {
        if (shelf.Holds(id)) _open.Add(id);
    }
}
