namespace PrinterApp.PrinterSim.Http;

/// <param name="Path">Without the query.</param>
/// <param name="Headers">Names are not case-sensitive.</param>
public sealed record HttpRequest(string Method, string Path, IReadOnlyDictionary<string, string> Headers, ReadOnlyMemory<byte> Body)
{
    public string Header(string name) => Headers.GetValueOrDefault(name, "");

    public bool IsRead => Method is "GET" or "HEAD";
}
