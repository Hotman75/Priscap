namespace PrinterApp.Printing.Jobs;

/// <summary>A cancellation that comes a little after another one, to let an answer arrive that is worth waiting for.</summary>
internal sealed class Patience : IDisposable
{
    private readonly CancellationTokenSource _late = new();
    private readonly CancellationTokenRegistration _registration;

    /// <param name="delay">Asked at the moment of the cancellation.</param>
    public Patience(Func<TimeSpan> delay, CancellationToken cancellation) =>
        _registration = cancellation.Register(() => _late.CancelAfter(delay()));

    public CancellationToken Token => _late.Token;

    public void Dispose()
    {
        _registration.Dispose();
        _late.Dispose();
    }
}
