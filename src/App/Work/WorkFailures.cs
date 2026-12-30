using PrinterApp.App.Documents;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;

namespace PrinterApp.App.Work;

/// <summary>Turns what can go wrong with the pages, and with the files they are in, into what the interface understands.</summary>
internal static class WorkFailures
{
    /// <summary>What Windows says when a disk, or the share of a user on it, is full.</summary>
    private const int HandleDiskFull = unchecked((int)0x80070027), DiskFull = unchecked((int)0x80070070);

    public static T Translate<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception ex) when (Of(ex) is { } failure)
        {
            throw failure;
        }
    }

    public static void Translate(Action work) => Translate(() =>
    {
        work();
        return true;
    });

    public static bool IsDiskFull(Exception ex) => ex is IOException { HResult: HandleDiskFull or DiskFull };

    private static BridgeException? Of(Exception ex) => ex switch
    {
        ObjectDisposedException => new(BridgeErrorCodes.PagesGone),
        ArgumentException => new(BridgeErrorCodes.InvalidRequest, inner: ex),
        // Without the cause: it may hold a path.
        DocumentException document => new(DocumentFailures.CodeOf(document.Error)),
        TiffTooLargeException => new(BridgeErrorCodes.TiffTooLarge),
        TextReadingException => new(BridgeErrorCodes.TextNotRead, inner: ex),
        IOException or UnauthorizedAccessException => new(IsDiskFull(ex) ? BridgeErrorCodes.DiskFull : BridgeErrorCodes.StorageFailed, inner: ex),
        _ => null,
    };
}
