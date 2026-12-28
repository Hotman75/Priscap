namespace PrinterApp.Recorder.Reading;

/// <summary>What the printer answered to one request, exactly.</summary>
/// <param name="Status">Null if there was no answer.</param>
/// <param name="Body">Null if there is none worth keeping.</param>
/// <param name="Problem">Why there is no answer or no body.</param>
internal sealed record Answer(string Method, int Port, string Path, int? Status, IReadOnlyDictionary<string, string> Headers, byte[]? Body, string? Problem)
{
    public bool IsIpp => Method == "POST";
}
