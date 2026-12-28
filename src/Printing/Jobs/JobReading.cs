using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Jobs;

/// <summary>What the printer says of a job at one moment.</summary>
/// <param name="State">The number of RFC 8011, section 5.3.7. Null when the printer does not know the job, or will not speak of it.</param>
internal sealed record JobReading(int? State, int Printed, IReadOnlyList<string> Reasons)
{
    public const int Canceled = 7;

    private const int Pending = 3, Held = 4, Processing = 5, Stopped = 6, Aborted = 8, Completed = 9;

    public static IReadOnlyList<string> Attributes { get; } = ["job-state", "job-state-reasons", "job-impressions-completed"];

    public static JobReading Forgotten { get; } = new(null, 0, []);

    public PrintPhase Phase => State switch
    {
        Pending or Held => PrintPhase.Waiting,
        Stopped => PrintPhase.Stopped,
        _ => PrintPhase.Printing,
    };

    /// <summary>The job tells nothing more than that the printer stopped.</summary>
    public bool IsBareStop => Phase == PrintPhase.Stopped && Reasons.All(r => r == "printer-stopped");

    /// <summary>The printer itself, asked about such a stop, waits for somebody: no paper, an open door.</summary>
    public bool NeedsSomebody { get; init; }

    /// <summary>The job has begun: some of it may be on paper.</summary>
    public bool HasBegun => State is Processing or Stopped;

    public bool WaitsForDocument => Reasons.Any(r => r is "job-incoming" or "job-data-insufficient");

    /// <summary>Null as long as the job is not over.</summary>
    public PrintResult? Result => State switch
    {
        null => PrintResult.Unknown,
        Canceled => PrintResult.Canceled,
        Aborted => PrintResult.Aborted,
        Completed => PrintResult.Completed,
        _ => null,
    };

    /// <summary>Null when the answer says nothing: worth asking again.</summary>
    public static JobReading? From(IppResponse answer)
    {
        if (answer.Status is IppStatus.NotFound or IppStatus.Gone or IppStatus.OperationNotSupported or IppStatus.NotPossible
            or IppStatus.Forbidden or IppStatus.NotAuthenticated or IppStatus.NotAuthorized) return Forgotten;
        if (!answer.IsSuccess || !answer.Job.TryGetFirst("job-state", out var state) || state.AsInteger() is not { } number) return null;
        var printed = answer.Job.TryGetFirst("job-impressions-completed", out var count) ? count.AsInteger() ?? 0 : 0;
        return new(number, Math.Max(0, printed), [.. answer.Job["job-state-reasons"].Select(r => r.AsText()).OfType<string>().Where(r => r != "none")]);
    }
}
