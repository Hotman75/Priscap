namespace PrinterApp.Discovery.Scan;

/// <summary>Lets callers through one by one, evenly spaced: never a burst.</summary>
internal sealed class Pacer(TimeProvider clock, int perSecond) : IDisposable
{
    private readonly SemaphoreSlim _turn = new(1);
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(1) / perSecond;
    private long? _last;

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            while (_last is { } last && _interval - clock.GetElapsedTime(last) is var left && left > TimeSpan.Zero)
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds)), clock, cancellationToken);
            _last = clock.GetTimestamp();
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose() => _turn.Dispose();
}
