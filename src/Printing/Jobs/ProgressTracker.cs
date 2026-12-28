using System.Diagnostics;

namespace PrinterApp.Printing.Jobs;

/// <summary>Gathers what the sending and the following say, over all the jobs of a print.</summary>
internal sealed class ProgressTracker(IProgress<PrintProgress>? listener, int toSend, int toPrint, int parts, TimeSpan briefStop)
{
    private readonly Lock _lock = new();
    private PrintProgress _now = new(PrintPhase.Sending, 0, toSend, 0, toPrint, []);
    private int _printedBefore;
    private int _sentBefore;
    private int _sentInPart;
    private int _handedOver;
    private long? _stoppedAt;

    public int Printed
    {
        get
        {
            lock (_lock) return _now.Printed;
        }
    }

    public void Start() => Tell(p => p);

    /// <summary>A part refused by a busy printer starts again from its first side.</summary>
    public void PartStarted() => Tell(p =>
    {
        _sentInPart = 0;
        return p;
    });

    public void SideSent() => Tell(p => p with { Sent = Math.Max(p.Sent, _sentBefore + ++_sentInPart) });

    /// <summary>The printer answered to a whole document, or will not any more.</summary>
    public void PartHandedOver() => Tell(p => p with { IsHandedOver = ++_handedOver >= parts });

    /// <param name="isSent">False while pages are still leaving: a job that waits for them is not waiting for the printer.</param>
    public void Read(JobReading reading, bool isSent) => Tell(p =>
    {
        var isBrief = IsBriefStop(reading) && p.Phase != PrintPhase.Stopped;
        return p with
        {
            Phase = p.Phase == PrintPhase.Canceling || isBrief ? p.Phase
                : reading.Phase == PrintPhase.Stopped ? PrintPhase.Stopped
                : isSent || reading.Printed > 0 ? reading.Phase
                : PrintPhase.Sending,
            Printed = Math.Clamp(_printedBefore + reading.Printed, p.Printed, p.ToPrint),
            Reasons = isBrief ? p.Reasons : reading.Reasons,
            IsRunning = reading.IsRunning,
            // Asked only once canceled, it no longer tells whether it had begun.
            IsJobKnown = p.IsJobKnown || (reading.State is not null && p.Phase != PrintPhase.Canceling),
            WaitsForPaper = reading.WaitsForPaper,
        };
    });

    /// <param name="impressions">Those of the job that just ended.</param>
    public void PartEnded(int impressions) => Tell(p =>
    {
        // A printer that forgets a job had already told of some of its pages.
        _printedBefore = Math.Clamp(_printedBefore + impressions, p.Printed, p.ToPrint);
        _sentBefore = p.Sent;
        return p with { Printed = _printedBefore };
    });

    public void Canceling() => Tell(p => p with { Phase = PrintPhase.Canceling });

    /// <summary>The printer gives no reason that needs somebody, and has only just done so.</summary>
    private bool IsBriefStop(JobReading reading)
    {
        if (!reading.IsBareStop || reading.NeedsSomebody)
        {
            _stoppedAt = null;
            return false;
        }
        _stoppedAt ??= Stopwatch.GetTimestamp();
        return Stopwatch.GetElapsedTime(_stoppedAt.Value) < briefStop;
    }

    private void Tell(Func<PrintProgress, PrintProgress> change)
    {
        // Told under the lock, so that the listener never goes back in time.
        lock (_lock)
        {
            var before = _now;
            _now = change(before);
            if (_now.Reasons.SequenceEqual(before.Reasons)) _now = _now with { Reasons = before.Reasons };
            if (_now != before || _now.Sent == 0) listener?.Report(_now);
        }
    }
}
