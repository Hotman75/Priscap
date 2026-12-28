namespace PrinterApp.Ipp.Client;

public sealed record IppClientOptions
{
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>For a whole exchange that carries no document.</summary>
    public TimeSpan AnswerTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long a document may stop moving forward. There is no limit on the whole transfer:
    /// a printer takes the pages at the pace it prints them.
    /// </summary>
    public TimeSpan DocumentStallTimeout { get; init; } = TimeSpan.FromMinutes(2);

    public int MaximumResponseLength { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// Asks the printer for its agreement before sending a document. Off by default, because
    /// some printers never answer that question and each document would then start late.
    /// </summary>
    public bool ExpectContinue { get; init; }

    /// <summary>The name shown in the job list of the printer. Nothing is sent when it is null.</summary>
    public string? UserName { get; init; }

    /// <summary>
    /// Asked about a certificate the system does not trust, which is the case of nearly every printer.
    /// Without it, such a certificate is refused.
    /// </summary>
    public Func<DeviceCertificate, bool>? AcceptCertificate { get; init; }
}
