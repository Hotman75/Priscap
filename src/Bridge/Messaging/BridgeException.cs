namespace PrinterApp.Bridge.Messaging;

/// <summary>A failure the interface can explain: a message key and its parameters, never a sentence.</summary>
public sealed class BridgeException(
    string code, IReadOnlyDictionary<string, string>? parameters = null, Exception? inner = null)
    : Exception(code, inner)
{
    public string Code { get; } = code;

    public IReadOnlyDictionary<string, string> Parameters { get; } = parameters ?? new Dictionary<string, string>();
}
