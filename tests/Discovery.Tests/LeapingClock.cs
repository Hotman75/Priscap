namespace PrinterApp.Discovery.Tests;

/// <summary>Whoever waits is woken at once, and the time has passed.</summary>
internal sealed class LeapingClock : TimeProvider
{
    private readonly Lock _gate = new();
    private TimeSpan _now;

    public TimeSpan Now
    {
        get { lock (_gate) return _now; }
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Now.Ticks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime < TimeSpan.Zero) return new Woken();
        lock (_gate) _now += dueTime;
        ThreadPool.QueueUserWorkItem(_ => callback(state));
        return new Woken();
    }

    private sealed class Woken : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() { }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
