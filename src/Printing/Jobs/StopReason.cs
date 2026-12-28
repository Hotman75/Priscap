using PrinterApp.Devices.Status;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Jobs;

/// <summary>Asks a printer whether it stopped because it needs somebody: a job often says only that the printer stopped.</summary>
internal static class StopReason
{
    /// <summary>The print is still being followed meanwhile.</summary>
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(5);

    /// <summary>A printer may tell its fault before it says that it stopped.</summary>
    private static bool IsFault(Condition condition) => condition.Severity == ConditionSeverity.Attention
        && condition.Kind is ConditionKind.PaperEmpty or ConditionKind.PaperJam or ConditionKind.CoverOpen or ConditionKind.SupplyEmpty
        && condition.Reason.EndsWith("-error", StringComparison.Ordinal);

    /// <returns>False when the printer does not tell.</returns>
    public static async Task<bool> NeedsSomebodyAsync(IppClient client, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(LongestAnswer);
        try
        {
            var answer = await client.GetPrinterAttributesAsync(IppStatusReader.Attributes, cancellationToken: limit.Token);
            return answer.IsSuccess && IppStatusReader.Read(answer.Printer, DateTimeOffset.UtcNow).Conditions
                .Any(c => c.Severity == ConditionSeverity.Blocking ? !ConditionReader.IsUnexplained(c) : IsFault(c));
        }
        catch (Exception ex) when (ex is IppTransportException or IppFormatException || (ex is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return false;
        }
    }
}
