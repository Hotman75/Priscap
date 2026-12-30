using System.Collections.Immutable;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Export;
using PrinterApp.Imaging;
using PrinterApp.TextEdit;

namespace PrinterApp.App.Work;

/// <summary>Shows the words of a page, and writes one of them again. Reading and drawing do not hold the desk.</summary>
internal sealed class WordEditor(PageReader reader)
{
    /// <summary>In pixels per inch: enough to know the letters, and not more than the paper shows.</summary>
    private const int Lowest = 200, Highest = 600;
    private const double PointsPerInch = 72, UsualResolution = 300;

    /// <exception cref="BridgeException">The page is gone, or cannot be read.</exception>
    public PageWords Read(Desk desk, int page, CancellationToken cancellationToken) => WorkFailures.Translate(() =>
    {
        var (words, size) = Open(desk, page, (open, words) => (words, open.GetPageSize(0)), cancellationToken);
        var (width, height) = ((int)Math.Round(size.Width / PointsPerInch * UsualResolution), (int)Math.Round(size.Height / PointsPerInch * UsualResolution));
        return new PageWords(
            [.. words.Select((word, index) => (word, index)).Where(w => TextCorrector.CanCorrect(w.word, width, height)).Select(w => Describe(w.word, w.index))],
            TextCorrector.Families);
    });

    /// <exception cref="BridgeException">The page changed meanwhile, or the word cannot be written again. The page is as it was.</exception>
    public WordChanged Correct(Desk desk, WordChange change, CancellationToken cancellationToken) => WorkFailures.Translate(() =>
    {
        if (!WritableText.IsWritable(change.Text)) throw new BridgeException(BridgeErrorCodes.WordNotCorrected);
        var seen = Find(desk, change.Page);
        return Open(desk, change.Page, (open, words) =>
        {
            if (change.Index < 0 || change.Index >= words.Count || words[change.Index].Text != change.Was) throw new BridgeException(BridgeErrorCodes.PagesGone);
            var (image, resolution) = PageDrawing.Draw(open, 0, Highest, cancellationToken, Lowest);
            var correction = TextCorrector.Correct(image, words, change.Index, change.Text, change.Font, cancellationToken)
                ?? throw new BridgeException(BridgeErrorCodes.WordNotCorrected);
            var picture = new MemoryStream();
            PngEncoder.Encode(correction.Picture, resolution, picture);
            picture.Position = 0;
            var place = correction.Place;
            var where = new PatchPlace(
                (double)place.X / image.Width, (double)place.Y / image.Height, (double)place.Width / image.Width, (double)place.Height / image.Height);
            desk.Edit(document =>
            {
                if (document.Correct(seen, picture, where, cancellationToken) is null) throw new BridgeException(BridgeErrorCodes.PagesGone);
            });
            return new WordChanged(correction.Family, correction.Fits);
        }, cancellationToken);
    });

    private T Open<T>(Desk desk, int page, Func<IOpenDocument, IReadOnlyList<PageWord>, T> work, CancellationToken cancellationToken)
    {
        var document = desk.Document;
        var language = reader.Languages.Used ?? throw new BridgeException(BridgeErrorCodes.TextNotRead);
        ImmutableArray<EditedPage> pages = [Find(desk, page)];
        using var open = document.Open(pages);
        return work(open, reader.Read(document, pages, open, language, cancellationToken)[0]);
    }

    private static EditedPage Find(Desk desk, int page) =>
        desk.Document.Pages.FirstOrDefault(p => p.Id == page) ?? throw new BridgeException(BridgeErrorCodes.PagesGone);

    /// <summary>The frame around the word, even when its line leans a little.</summary>
    private static EditableWord Describe(PageWord word, int index)
    {
        var (start, end, top) = (word.Start, word.End, word.Top);
        double[] across = [start.X, end.X, top.X, top.X + end.X - start.X], down = [start.Y, end.Y, top.Y, top.Y + end.Y - start.Y];
        return new(index, word.Text, across.Min(), down.Min(), across.Max() - across.Min(), down.Max() - down.Min());
    }
}
