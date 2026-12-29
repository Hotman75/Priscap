namespace PrinterApp.App.Ink;

/// <summary>
/// Reads the ink counters after a print, now and twice later, then once more if they still moved: a printer goes
/// on looking after its head for some minutes, seven or eight on a real one. Never holds a print, and only reads.
/// </summary>
/// <param name="isSettled">Whether the counters have stopped moving.</param>
/// <param name="waits">Before each reading. The last one is only for counters that still move.</param>
internal sealed class PrintInkWatch(Func<Guid, CancellationToken, Task> read, Func<Guid, bool> isSettled, IReadOnlyList<TimeSpan>? waits = null)
{
    /// <summary>In all, less than <see cref="InkCauses.Aftermath"/>: later, what is read is no longer told to be of the print.</summary>
    internal static readonly TimeSpan[] Waits = [TimeSpan.Zero, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(4)];

    private readonly IReadOnlyList<TimeSpan> _waits = waits ?? Waits;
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
            for (var count = 0; count < _waits.Count; count++)
            {
                if (count > 0 && count == _waits.Count - 1 && isSettled(printer)) break;
                await Task.Delay(_waits[count], turn.Token);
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
