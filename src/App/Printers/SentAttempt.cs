using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Writing;

namespace PrinterApp.App.Printers;

/// <summary>Writes down what one press of a button sent to a printer, then what came of it.</summary>
internal sealed class SentAttempt(SentLog log, Guid printer, TimeProvider clock)
{
    private readonly Dictionary<PrinterWrite, SentRecord> _records = [];

    /// <summary>Written down before the answer is known: the application may be closed meanwhile.</summary>
    public void Note(PrinterWrite write, WriteOutcome outcome)
    {
        var record = _records.GetValueOrDefault(write) ?? new(Guid.NewGuid(), clock.GetUtcNow(), KindOf(write), write.Colors, SentResult.Unknown)
        {
            Minutes = write.Minutes,
            Sound = write.Sound?.ToLevel(),
            Language = write.Language?.ToString(),
        };
        Put(write, record with { Result = ResultOf(write, outcome) });
    }

    /// <summary>To call when the printer was read again.</summary>
    /// <param name="hasGoneOn">What the user wanted. Null when the printer did not tell.</param>
    public void Conclude(bool? hasGoneOn)
    {
        foreach (var (write, record) in _records.ToList())
        {
            var result = hasGoneOn switch
            {
                null => record.Result,
                // It was seen, and is worth more than whether the printer goes on.
                _ when record.Result == SentResult.AcceptedWithOtherChanges => record.Result,
                false => SentResult.NotResumed,
                true => SentResult.Accepted,
            };
            if (result != record.Result) Put(write, record with { Result = result });
        }
    }

    private void Put(PrinterWrite write, SentRecord record)
    {
        _records[write] = record;
        log.Put(printer, record);
    }

    private static SentActionKind KindOf(PrinterWrite write) => Enum.Parse<SentActionKind>(write.Kind.ToString());

    private static SentResult ResultOf(PrinterWrite write, WriteOutcome outcome) => outcome switch
    {
        WriteOutcome.Done => SentResult.Accepted,
        WriteOutcome.DoneWithOtherChanges => SentResult.AcceptedWithOtherChanges,
        WriteOutcome.NotTaken => write.Kind == PrinterWriteKind.ContinueWithCartridge ? SentResult.NotResumed : SentResult.NotTaken,
        _ => SentResult.Unknown,
    };
}
