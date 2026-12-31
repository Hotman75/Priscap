using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

/// <summary>Opens the pictures that only the system can read, through copies that go away with the document.</summary>
internal sealed class SystemPictureOpener(IPictureConverter pictures, PrivateFolder folder)
{
    /// <summary>Each page is a file kept open.</summary>
    internal const int MostPages = 500;

    /// <returns>Null when it is no such picture.</returns>
    /// <exception cref="DocumentException"/>
    /// <exception cref="BridgeException">This computer cannot read it, or has no room left.</exception>
    public IOpenDocument? TryOpen(string path, CancellationToken cancellationToken)
    {
        try
        {
            return SystemPictures.KindOf(path) switch
            {
                SystemPicture.Heic => OpenPhoto(path, cancellationToken),
                SystemPicture.Tiff => OpenPages(path, cancellationToken),
                _ => null,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without the cause: it may hold the path.
            if (WorkFailures.IsDiskFull(ex)) throw new BridgeException(BridgeErrorCodes.DiskFull);
            throw new DocumentException(DocumentError.Unreadable);
        }
    }

    private IOpenDocument OpenPhoto(string path, CancellationToken cancellationToken)
    {
        var copy = NewPlace();
        try
        {
            if (!pictures.TryConvert(path, copy)) throw new BridgeException(BridgeErrorCodes.PictureNotRead);
            return DocumentOpener.Open(new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.DeleteOnClose), cancellation: cancellationToken);
        }
        catch
        {
            // Already gone if it was open.
            File.Delete(copy);
            throw;
        }
    }

    private IOpenDocument OpenPages(string path, CancellationToken cancellationToken)
    {
        var copies = new List<Stream>();
        var pages = new List<IOpenDocument>();
        try
        {
            if (!pictures.TrySplit(path, NewPage, cancellationToken) || copies.Count == 0) throw new BridgeException(BridgeErrorCodes.PictureNotRead);
            foreach (var copy in copies) pages.Add(DocumentOpener.Open(copy, cancellation: cancellationToken));
            return pages.Count == 1 ? pages[0] : new PictureStack(pages);
        }
        catch
        {
            pages.ForEach(p => p.Dispose());
            copies.ForEach(c => c.Dispose());
            throw;
        }

        Stream NewPage()
        {
            if (copies.Count == MostPages) throw new DocumentException(DocumentError.TooLarge);
            var copy = new FileStream(NewPlace(), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.DeleteOnClose);
            copies.Add(copy);
            return copy;
        }
    }

    private string NewPlace() => folder.PathOf(Guid.NewGuid().ToString("N"));
}
