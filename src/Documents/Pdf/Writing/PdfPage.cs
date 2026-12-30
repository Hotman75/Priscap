namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>A page to be written.</summary>
public abstract record PdfPage
{
    private protected PdfPage()
    {
    }

    /// <summary>Laid over the page without being seen, to be searched and copied.</summary>
    public IReadOnlyList<PageWord> Words { get; init; } = [];
}

/// <summary>As it is in its own document. See <see cref="PdfWriter.CanKeep"/>.</summary>
public sealed record KeptPage(PageOrigin Origin) : PdfPage;

/// <summary>A page wholly covered by a picture.</summary>
/// <param name="Jpeg">In gray or in color, seen upright.</param>
public sealed record PicturePage(PageSize Size, byte[] Jpeg) : PdfPage;
