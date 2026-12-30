namespace PrinterApp.Devices.Queues;

/// <summary>The print queues of the system. Each method may take a while, and fails with <see cref="PrintQueueException"/>.</summary>
public interface IPrintQueues
{
    /// <summary>Without their documents.</summary>
    IReadOnlyList<SystemPrinter> Read();

    /// <returns>In the order of printing.</returns>
    IReadOnlyList<QueuedDocument> ReadDocuments(string queue);

    void SetPaused(string queue, bool isPaused);

    void SetMarkedOffline(string queue, bool isOffline);

    /// <summary>Deletes this document only. It may stay a moment in the queue.</summary>
    void Delete(string queue, int document);
}

public enum PrintQueueProblem
{
    Other,

    /// <summary>The part of the system that prints does not run.</summary>
    ServiceStopped,

    /// <summary>The system does not let this user do it.</summary>
    Refused,

    /// <summary>The system has not answered yet. What was asked may still be done.</summary>
    Late,
}

public sealed class PrintQueueException(PrintQueueProblem problem, Exception? inner = null) : Exception($"The print queues of the system did not answer as expected: {problem}.", inner)
{
    public PrintQueueProblem Problem { get; } = problem;
}

/// <summary>For a system whose queues cannot be read.</summary>
public sealed class NoPrintQueues : IPrintQueues
{
    public IReadOnlyList<SystemPrinter> Read() => throw new PrintQueueException(PrintQueueProblem.Other);

    public IReadOnlyList<QueuedDocument> ReadDocuments(string queue) => throw new PrintQueueException(PrintQueueProblem.Other);

    public void SetPaused(string queue, bool isPaused) => throw new PrintQueueException(PrintQueueProblem.Other);

    public void SetMarkedOffline(string queue, bool isOffline) => throw new PrintQueueException(PrintQueueProblem.Other);

    public void Delete(string queue, int document) => throw new PrintQueueException(PrintQueueProblem.Other);
}
