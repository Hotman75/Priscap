using PrinterApp.Devices.Queues;

namespace PrinterApp.WindowsPlatform.Printing.Spooler;

/// <summary>Reads the state of a document in a queue of Windows, a set of flags.</summary>
public static class JobStatus
{
    private const uint Paused = 0x1;
    private const uint Error = 0x2;
    private const uint Deleting = 0x4;
    private const uint Printing = 0x10;
    private const uint Offline = 0x20;
    private const uint PaperOut = 0x40;
    private const uint Printed = 0x80;
    private const uint Deleted = 0x100;
    private const uint Blocked = 0x200;
    private const uint UserIntervention = 0x400;
    private const uint Complete = 0x1000;
    private const uint Retained = 0x2000;

    public static QueuedDocumentState Of(uint status) =>
        Has(status, Deleting | Deleted) ? QueuedDocumentState.Deleting
        : Has(status, Blocked | UserIntervention) ? QueuedDocumentState.Failed
        : Has(status, Error) ? Has(status, Printing) ? QueuedDocumentState.Retrying : QueuedDocumentState.Failed
        : Has(status, Printed | Complete | Retained) ? QueuedDocumentState.Printed
        : Has(status, Paused) ? QueuedDocumentState.Paused
        : Has(status, Offline | PaperOut) ? QueuedDocumentState.Held
        : Has(status, Printing) ? QueuedDocumentState.Printing
        : QueuedDocumentState.Waiting;

    private static bool Has(uint status, uint flags) => (status & flags) != 0;
}
