namespace PrinterApp.Devices.Status;

/// <summary>A reason is a word and, most often, how serious it is: "media-empty-error".</summary>
/// <param name="Severity">"-report", "-warning" or "-error"; empty when the printer does not tell.</param>
internal readonly record struct ReasonParts(string Word, string Severity)
{
    public const string Report = "-report", Warning = "-warning", Error = "-error";

    /// <summary>Registered words that end like a severity: "input-media-tray-feed-error" is a whole word.</summary>
    private static readonly string[] WholeEnds = ["-feed-error", "-unrecoverable-storage-error"];

    /// <summary>The word itself says that something went wrong.</summary>
    public bool IsFailure => EndsWhole(Word);

    public static ReasonParts Of(string reason)
    {
        if (!EndsWhole(reason))
        {
            foreach (var severity in (ReadOnlySpan<string>)[Report, Warning, Error])
            {
                if (reason.EndsWith(severity, StringComparison.Ordinal)) return new(reason[..^severity.Length], severity);
            }
        }
        return new(reason, "");
    }

    private static bool EndsWhole(string word) => WholeEnds.Any(e => word.EndsWith(e, StringComparison.Ordinal));
}
