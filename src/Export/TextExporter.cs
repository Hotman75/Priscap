using PrinterApp.Documents;
using PrinterApp.Export.Texts;

namespace PrinterApp.Export;

/// <summary>Writes what was read on pages as a text to go on with. The pictures of the pages are not in it.</summary>
public static class TextExporter
{
    /// <param name="words">Of each page, in the order they are read.</param>
    /// <param name="details">For the formats that hold a title and a language.</param>
    /// <param name="output">Left open.</param>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static void Write(IOpenDocument document, IReadOnlyList<IReadOnlyList<PageWord>> words, TextFormat format, TextDetails details, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNotEqual(words.Count, document.PageCount, nameof(words));
        List<TextPage> pages = [];
        for (var page = 0; page < words.Count; page++)
        {
            cancellation.ThrowIfCancellationRequested();
            pages.Add(TextLayout.Of(words[page], document.GetPageSize(page)));
        }
        // Made apart: such a file is written in several goes, and a drive may stop in the middle.
        using var file = new MemoryStream();
        switch (format)
        {
            case TextFormat.Word: WordFile.Write(pages, file); break;
            case TextFormat.OpenDocument: OpenDocumentFile.Write(pages, file); break;
            case TextFormat.Plain: PlainTextFile.Write(pages, file); break;
            case TextFormat.Markdown: MarkdownFile.Write(TextOutline.Of(pages), file); break;
            case TextFormat.WebPage: HtmlFile.Write(TextOutline.Of(pages), details, file); break;
            case TextFormat.Epub: EpubFile.Write(TextOutline.Of(pages), details, file); break;
            case TextFormat.Slides: SlidesFile.Write(pages, file); break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
        file.WriteTo(output);
    }
}
