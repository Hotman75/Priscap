using PrinterApp.Devices.Status;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Jobs;

/// <summary>What a printer that stopped waits for.</summary>
internal enum StopNeed
{
    /// <summary>The printer does not tell.</summary>
    Untold,

    /// <summary>Only paper: nothing went wrong with a page.</summary>
    Paper,

    Somebody,
}

/// <summary>Asks a printer whether it stopped because it needs somebody: a job often says only that the printer stopped.</summary>
internal static class StopReason
{
    /// <summary>The print is still being followed meanwhile.</summary>
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(5);

    /// <summary>A printer may tell its fault before it says that it stopped.</summary>
    private static bool IsFault(Condition condition) => condition.Severity == ConditionSeverity.Attention
        && condition.Kind is ConditionKind.PaperEmpty or ConditionKind.PaperJam or ConditionKind.CoverOpen or ConditionKind.SupplyEmpty
        && condition.Reason.EndsWith("-error", StringComparison.Ordinal);

    public static async Task<StopNeed> AskAsync(IppClient client, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(LongestAnswer);
        try
        {
            var answer = await client.GetPrinterAttributesAsync(IppStatusReader.Attributes, cancellationToken: limit.Token);
            if (!answer.IsSuccess) return StopNeed.Untold;
            var needs = IppStatusReader.Read(answer.Printer, DateTimeOffset.UtcNow).Conditions
                .Where(c => c.Severity == ConditionSeverity.Blocking ? !ConditionReader.IsUnexplained(c) : IsFault(c)).ToList();
            return needs.Count == 0 ? StopNeed.Untold : needs.All(c => c.Kind == ConditionKind.PaperEmpty) ? StopNeed.Paper : StopNeed.Somebody;
        }
        catch (Exception ex) when (ex is IppTransportException or IppFormatException || (ex is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return StopNeed.Untold;
        }
    }
}
