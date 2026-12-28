using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.Printing.Jobs;

namespace PrinterApp.App.Printing;

/// <summary>Tells whether a print stopped on the way. Waiting for paper before the first page interrupts nothing.</summary>
internal sealed class PrintInterruption
{
    private bool _hasBegun, _isStopped, _wasStopped, _hasLackedPaper, _isKnown;

    public void Follow(PrintProgress progress)
    {
        _isKnown |= progress.IsJobKnown;
        if (progress.WaitsForPaper && progress.Printed == 0)
        {
            // The printer may say what it waits for some time after it stopped.
            _isStopped = false;
            _hasBegun = _wasStopped;
            _hasLackedPaper = true;
            return;
        }
        _hasBegun |= progress.Printed > 0 || (progress.IsRunning && progress.Phase != PrintPhase.Canceling);
        if (_hasBegun && progress.Phase == PrintPhase.Stopped)
        {
            _isStopped = true;
        }
        else if (_isStopped)
        {
            (_isStopped, _wasStopped) = (false, true);
        }
    }

    public PrintEnding EndingOf(PrintRun end)
    {
        if (_isStopped || _wasStopped) return PrintEnding.Interrupted;
        var isWhole = end.ToPrint > 0 && end.Printed >= end.ToPrint;
        var hasBegun = _hasBegun || end.Printed > 0;
        return end switch
        {
            // Without a single page counted, the paper may have run out after some.
            { Stage: PrintStage.Completed } => _hasLackedPaper && end.Printed == 0 ? PrintEnding.Unclear : PrintEnding.Regular,
            // Pages had left for a printer that says nothing before it has them all: some may be on paper.
            { Stage: PrintStage.Canceled or PrintStage.Aborted, Sent: > 0 } when !hasBegun && !_isKnown => PrintEnding.Unclear,
            { Stage: PrintStage.Canceled or PrintStage.Aborted } => hasBegun ? PrintEnding.Interrupted : PrintEnding.Regular,
            // A printer that is not heard any more may finish alone.
            { Stage: PrintStage.Unknown } or { Failure: PrintFailure.ContactLost } => isWhole ? PrintEnding.Regular : PrintEnding.Unclear,
            // The job is canceled when the app cannot go on.
            _ => hasBegun ? PrintEnding.Interrupted : PrintEnding.Regular,
        };
    }
}
