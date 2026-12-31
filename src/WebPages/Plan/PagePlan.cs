using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Export.Texts;
using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Plan;

/// <summary>All that is needed to write a page.</summary>
/// <param name="Blocks">For a page read from the right, as seen in a mirror.</param>
/// <param name="Text">The look of most of its text.</param>
/// <param name="Backdrop">The color of the whole page. Null for white paper.</param>
internal sealed record PagePlan(Sheet Sheet, IReadOnlyList<Block> Blocks, Look Text, Surface? Backdrop, bool IsRightToLeft)
{
    /// <summary>The part of each side of the page that a backdrop covers.</summary>
    private const double Whole = 0.93;

    /// <param name="showsPictures">False for a sheet of a spreadsheet: a zero alone is a figure there, and not a circle of a drawing.</param>
    /// <exception cref="DocumentException">The page cannot be drawn.</exception>
    public static PagePlan Make(IOpenDocument document, int page, IReadOnlyList<PageWord> read, ITextRecognizer recognizer, string language, bool showsPictures, CancellationToken cancellation)
    {
        if (showsPictures) read = DrawnRounds.Drop(read);
        var sheet = SheetReader.Read(document, page, read, cancellation);
        var views = SheetViews.Of(sheet, cancellation);
        var reader = new PlaceReader(sheet, recognizer, language, cancellation);
        var (shapes, found) = new CellReader(sheet, reader).Read(ShapeFinder.Find(sheet, views, cancellation));
        SheetWord[] words = [.. sheet.Words.Where(w => !shapes.Any(s => ReadShapes.IsTick(s, w) || ReadShapes.IsDash(s, w))), .. found];
        (shapes, var all) = new LeftoverReader(sheet, views, reader).Read(shapes, words, cancellation);
        var seen = WordFinder.See(sheet, all, shapes, cancellation);

        var isRightToLeft = TextDirection.IsRightToLeft(seen.Select(w => w.Text));
        if (isRightToLeft)
        {
            shapes = [.. shapes.Select(s => s.Mirror(sheet.Width))];
            seen = [.. seen.Select(w => w with { Ink = w.Ink with { Box = w.Ink.Box.Mirror(sheet.Width) }, Box = w.Box.Mirror(sheet.Width), Dot = sheet.Width - w.Dot, ReadAgainIn = w.ReadAgainIn?.Mirror(sheet.Width) })];
        }
        IReadOnlyList<Segment> segments = SegmentBuilder.Build(seen);
        var trials = new FontTrials(WebFont.Installed, PageBlur.Find(WebFont.Installed, segments, cancellation));
        (var real, shapes) = RereadCheck.Check(seen, shapes, trials);
        if (real.Count < seen.Count) segments = SegmentBuilder.Build(real);
        segments = AmountSpacing.Fix(SignFixer.Fix(segments, trials), trials);
        var text = new LookChooser(WebFont.Installed, trials).Choose(segments, cancellation);

        Surface? backdrop = null;
        if (shapes.OfType<Fill>().FirstOrDefault(f => f.Box.Width > Whole * sheet.Width && f.Box.Height > Whole * sheet.Height) is { } whole)
        {
            backdrop = Surface.Of(whole);
            shapes = [.. shapes.Where(s => !ReferenceEquals(s, whole)), .. whole.Children];
        }
        var blocks = ZonePlanner.Plan(new(0, 0, sheet.Width, sheet.Height), segments, shapes);
        if (showsPictures && blocks.Count == 0 && backdrop is null && PaleDrawing.Find(views, cancellation) is { } drawing) blocks = [drawing];
        return new(sheet, blocks, text, backdrop, isRightToLeft);
    }
}
