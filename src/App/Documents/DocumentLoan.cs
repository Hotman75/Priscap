using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Keeps a document open until disposed.</summary>
internal sealed class DocumentLoan(string id, string name, IOpenDocument document, Action giveBack) : IDisposable
{
    private Action? _giveBack = giveBack;

    /// <summary>The document, and those it joins.</summary>
    public IReadOnlyList<string> Ids { get; } = document is JoinedDocument joined ? [id, .. joined.PartIds] : [id];

    public string Name { get; } = name;

    public IOpenDocument Document { get; } = document;

    public void Dispose() => Interlocked.Exchange(ref _giveBack, null)?.Invoke();
}
