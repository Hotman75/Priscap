using System.Globalization;
using PrinterApp.App.Documents;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Export;
using PrinterApp.Phone;

namespace PrinterApp.App.Phone;

/// <summary>The scanned pages, as they are now on the desk, in files that a phone can keep.</summary>
internal sealed class PhoneScans(WorkService work, PrivateFolder folder)
{
    public int Pages => work.Of(PageDesk.Scan).Pages?.Length ?? 0;

    public PhoneFile? WritePdf(CancellationToken cancellationToken) =>
        Write("application/pdf", ".pdf", null, (pages, file) => PdfExporter.Write(pages, new PdfExportSettings(), file, cancellationToken));

    /// <param name="page">From one.</param>
    public PhoneFile? WritePicture(int page, CancellationToken cancellationToken) =>
        Write("image/jpeg", ".jpg", page, (pages, file) => PictureExporter.WriteJpeg(pages, page - 1, file, cancellationToken));

    private PhoneFile? Write(string mediaType, string extension, int? page, Action<IOpenDocument, Stream> write)
    {
        try
        {
            var document = work.Of(PageDesk.Scan).Document;
            using var pages = WorkFailures.Translate(document.Open);
            if (pages.PageCount == 0 || page > pages.PageCount) return null;
            var name = (FileNames.Clean(document.Name, extension) ?? "scan")
                + (page is { } number && pages.PageCount > 1 ? " - " + number.ToString(CultureInfo.InvariantCulture) : "") + extension;
            // Whole before it leaves: the phone is told its length, and a failure is still an answer.
            var file = new FileStream(folder.PathOf(Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);
            try
            {
                write(pages, file);
                file.Position = 0;
                return new(file, mediaType, name);
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }
        catch (BridgeException ex) when (ex.Code == BridgeErrorCodes.PagesGone)
        {
            return null;
        }
    }
}
