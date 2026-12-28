namespace PrinterApp.Documents;

/// <summary>Thrown by <see cref="DocumentOpener"/>, and by the document when one page only is at fault.</summary>
public sealed class DocumentException(DocumentError error, Exception? inner = null)
    : Exception($"The document cannot be used: {error}.", inner)
{
    public DocumentError Error { get; } = error;

    /// <summary>From zero. Null when the whole document is at fault, or when the page is not known.</summary>
    public int? PageIndex { get; init; }

    /// <summary>The same error, with the page where it was met.</summary>
    public static DocumentException OnPage(int pageIndex, DocumentException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(error.Error, error) { PageIndex = pageIndex };
    }
}
