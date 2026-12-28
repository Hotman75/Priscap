namespace PrinterApp.Recorder.Privacy;

/// <summary>Replaces each private value, everywhere, by a fictitious one of the same length.</summary>
internal sealed class Anonymizer(PrivateValues values)
{
    public PrivateValues Values => values;

    public string Clean(string text) => NetworkAddresses.Replace(values.Pattern.Replace(text, m => values.All[m.Value].Fake));

    /// <summary>The categories of the values that are still in a text.</summary>
    public IEnumerable<PrivateKind> Remaining(string text) => values.Pattern.Matches(text).Select(m => values.All[m.Value].Kind);
}
