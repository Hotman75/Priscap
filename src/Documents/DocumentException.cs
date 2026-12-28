namespace PrinterApp.Documents;

/// <summary>Thrown by <see cref="DocumentOpener"/>, and by the document when one page only is at fault.</summary>
public sealed class DocumentException(DocumentError error, Exception? inner = null)
    : Exception($"The document cannot be used: {error}.", inner)
{
    public DocumentError Error { get; } = error;
}
