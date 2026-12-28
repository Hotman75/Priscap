using PrinterApp.Documents.Images;
using PrinterApp.Documents.Opening;
using PrinterApp.Documents.Pdf;

namespace PrinterApp.Documents;

/// <summary>Opens PDF, JPEG, PNG, WebP, BMP and GIF files, recognised by their content and not by their name.</summary>
public static class DocumentOpener
{
    /// <summary>Others can still read, write, rename or delete the file while it is open.</summary>
    /// <param name="password">For a protected PDF. Neither kept nor written anywhere.</param>
    /// <exception cref="DocumentException"/>
    public static IOpenDocument Open(string path, string? password = null, CancellationToken cancellation = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        FileStream file;
        try
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 64 * 1024);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            throw new DocumentException(DocumentError.Unreadable, e);
        }
        return Open(file, password, cancellation);
    }

    /// <param name="content">Must be seekable. It belongs to the document from now on, and is closed even when this fails.</param>
    /// <param name="password">For a protected PDF. Neither kept nor written anywhere.</param>
    /// <exception cref="DocumentException"/>
    public static IOpenDocument Open(Stream content, string? password = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            if (!content.CanRead || !content.CanSeek) throw new ArgumentException("The stream must be readable and seekable.", nameof(content));
            cancellation.ThrowIfCancellationRequested();
            if (content.Length == 0) throw new DocumentException(DocumentError.Empty);
            return FileSignature.Read(content) switch
            {
                FileKind.Unknown => throw new DocumentException(DocumentError.UnsupportedFormat),
                FileKind.Pdf => PdfDocument.Open(content, password, cancellation),
                var kind => ImageDocument.Open(content, kind, cancellation),
            };
        }
        catch (Exception e)
        {
            content.Dispose();
            if (e is IOException or UnauthorizedAccessException) throw new DocumentException(DocumentError.Unreadable, e);
            throw;
        }
    }
}
