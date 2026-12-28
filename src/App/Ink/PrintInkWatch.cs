namespace PrinterApp.App.Ink;

/// <summary>
/// Reads the ink counters after a print, now and twice later: a printer goes on looking after its head for
/// some minutes, seven or eight on a real one. Never holds a print, and only reads.
/// </summary>
internal sealed class PrintInkWatch(Func<Guid, CancellationToken, Task> read, TimeSpan? step = null)
{
    private const int Readings = 3;

    private readonly TimeSpan _step = step ?? TimeSpan.FromMinutes(5);
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _following = [];

    /// <summary>To call when another print begins: the printer has better to do than to answer.</summary>
    public void Stop(Guid printer)
    {
        lock (_gate)
            if (_following.Remove(printer, out var turn)) turn.Cancel();
    }

    /// <summary>Takes the place of the print that was followed before.</summary>
    public async Task FollowAsync(Guid printer, CancellationToken cancellationToken)
    {
        using var turn = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_gate)
        {
            Stop(printer);
            _following[printer] = turn;
        }
        try
        {
            for (var count = 0; count < Readings; count++)
            {
                if (count > 0) await Task.Delay(_step, turn.Token);
                await read(printer, turn.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Another print began.
        }
        finally
        {
            lock (_gate)
                if (_following.GetValueOrDefault(printer) == turn) _following.Remove(printer);
        }
    }
}
