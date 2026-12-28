using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

public sealed record ProbeOptions
{
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan AnswerTimeout { get; init; } = TimeSpan.FromSeconds(8);

    /// <inheritdoc cref="IppClientOptions.AcceptCertificate"/>
    public Func<DeviceCertificate, bool>? AcceptCertificate { get; init; }
}
