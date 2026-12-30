using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Holds the open documents. One that is lent stays open until it is given back, even once removed from the shelf.</summary>
internal sealed class DocumentShelf : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _entries = [];
    private bool _isClosed;

    public event Action<string>? Removed;

    /// <param name="document">Belongs to the shelf from now on, even when it is refused.</param>
    /// <exception cref="BridgeException">The app is closing.</exception>
    public string Add(string name, IOpenDocument document)
    {
        var id = Guid.NewGuid().ToString("N");
        lock (_gate)
        {
            if (!_isClosed)
            {
                _entries.Add(id, new(name, document));
                return id;
            }
        }
        document.Dispose();
        throw new BridgeException(BridgeErrorCodes.Canceled);
    }

    public bool Holds(string id)
    {
        lock (_gate) return _entries.ContainsKey(id);
    }

    /// <exception cref="BridgeException">The document is no longer there.</exception>
    public DocumentLoan Borrow(string id)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var entry)) throw new BridgeException(BridgeErrorCodes.DocumentGone);
            entry.Holders++;
            return new(id, entry.Name, entry.Document, () => Release(entry));
        }
    }

    public void Remove(string id)
    {
        Entry? entry;
        lock (_gate)
        {
            if (!_entries.Remove(id, out entry)) return;
        }
        Removed?.Invoke(id);
        Release(entry);
    }

    public void Clear()
    {
        List<string> ids;
        lock (_gate) ids = [.. _entries.Keys];
        ids.ForEach(Remove);
    }

    public void Dispose()
    {
        lock (_gate) _isClosed = true;
        Clear();
    }

    private void Release(Entry entry)
    {
        lock (_gate)
        {
            if (--entry.Holders > 0) return;
        }
        entry.Document.Dispose();
    }

    private sealed class Entry(string name, IOpenDocument document)
    {
        public string Name { get; } = name;

        public IOpenDocument Document { get; } = document;

        /// <summary>The shelf is the first one.</summary>
        public int Holders { get; set; } = 1;
    }
}
