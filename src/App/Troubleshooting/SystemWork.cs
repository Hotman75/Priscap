using PrinterApp.Devices.Queues;

namespace PrinterApp.App.Troubleshooting;

/// <summary>Asks the system something that may take long and cannot be interrupted.</summary>
internal static class SystemWork
{
    /// <summary>A print service that hangs never answers.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    /// <exception cref="PrintQueueException">Also when the system did not answer in time. What was asked may still be done later.</exception>
    public static async Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(work, CancellationToken.None).WaitAsync(Longest, cancellationToken);
        }
        catch (TimeoutException ex)
        {
            throw new PrintQueueException(PrintQueueProblem.Other, ex);
        }
    }
}
