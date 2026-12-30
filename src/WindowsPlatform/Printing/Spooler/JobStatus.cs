using PrinterApp.Devices.Queues;

namespace PrinterApp.WindowsPlatform.Printing.Spooler;

/// <summary>Reads the state of a document in a queue of Windows, a set of flags.</summary>
public static class JobStatus
{
    private const uint Paused = 0x1;
    private const uint Error = 0x2;
    private const uint Deleting = 0x4;
    private const uint Printing = 0x10;
    private const uint Blocked = 0x200;
    private const uint UserIntervention = 0x400;

    public static QueuedDocumentState Of(uint status) =>
        Has(status, Deleting) ? QueuedDocumentState.Deleting
        : Has(status, Blocked | UserIntervention) ? QueuedDocumentState.Failed
        : Has(status, Error) ? Has(status, Printing) ? QueuedDocumentState.Retrying : QueuedDocumentState.Failed
        : Has(status, Paused) ? QueuedDocumentState.Paused
        : Has(status, Printing) ? QueuedDocumentState.Printing
        : QueuedDocumentState.Waiting;

    private static bool Has(uint status, uint flags) => (status & flags) != 0;
}
