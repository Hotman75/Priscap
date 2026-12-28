using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Keeps a document open until disposed.</summary>
internal sealed class DocumentLoan(string name, IOpenDocument document, Action giveBack) : IDisposable
{
    private Action? _giveBack = giveBack;

    public string Name { get; } = name;

    public IOpenDocument Document { get; } = document;

    public void Dispose() => Interlocked.Exchange(ref _giveBack, null)?.Invoke();
}
