using System.Runtime.CompilerServices;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Export;

namespace PrinterApp.App.Work;

/// <summary>Reads the text of pages, each of them once: measuring a file and then saving it share the work.</summary>
/// <param name="recognizer">Also for what a file needs to have read again while it is made.</param>
/// <param name="wanted">The language the user reads, for instance "fr".</param>
internal sealed class PageReader(ITextRecognizer recognizer, Func<string> wanted) : IDisposable
{
    private readonly ConditionalWeakTable<WorkingDocument, Dictionary<Reading, IReadOnlyList<PageWord>>> _known = [];
    private readonly SemaphoreSlim _turn = new(1);

    public ITextRecognizer Recognizer => recognizer;

    public TextLanguages Languages
    {
        get
        {
            var language = wanted();
            return new(language, recognizer.Choose(language));
        }
    }

    /// <param name="open">These same pages, open.</param>
    /// <exception cref="DocumentException">A page cannot be drawn.</exception>
    /// <exception cref="TextReadingException"/>
    public IReadOnlyList<IReadOnlyList<PageWord>> Read(
        WorkingDocument document, IReadOnlyList<EditedPage> pages, IOpenDocument open, string language, CancellationToken cancellationToken)
    {
        // Reading takes all the processors it finds: one at a time. The next one finds what the first has read.
        _turn.Wait(cancellationToken);
        try
        {
            var known = _known.GetOrCreateValue(document);
            // The other pages of the document stay known: their words may be corrected one page after the other.
            var wantedNow = pages.Concat(document.Pages).Select(p => new Reading(p, language)).ToHashSet();
            foreach (var old in known.Keys.Where(r => !wantedNow.Contains(r)).ToList()) known.Remove(old);
            var words = new IReadOnlyList<PageWord>[pages.Count];
            for (var i = 0; i < pages.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var reading = new Reading(pages[i], language);
                if (!known.TryGetValue(reading, out var found)) known[reading] = found = PageText.Read(open, i, recognizer, language, cancellationToken);
                words[i] = found;
            }
            return words;
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose() => _turn.Dispose();

    private sealed record Reading(EditedPage Page, string Language);
}
