using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>Looks for the ink that no word and no shape explains. It is read again, or kept as a picture: nothing is lost without a sign.</summary>
internal sealed class LeftoverReader(Sheet sheet, SheetViews views, PlaceReader reader)
{
    /// <summary>The back of the sheet, seen through the paper, is lighter.</summary>
    private const double Contrast = 90;

    /// <summary>A page with more of them is not one of text: reading them all would only take time.</summary>
    private const int MostReadings = 40;

    /// <summary>In pixels of the picture.</summary>
    private const int Around = 12;

    private int _readings;

    /// <returns>The shapes, with the pictures of what could not be read, and all the words that could be.</returns>
    public (IReadOnlyList<Shape> Shapes, IReadOnlyList<SheetWord> Words) Read(IReadOnlyList<Shape> shapes, IReadOnlyList<SheetWord> words, CancellationToken cancellation)
    {
        Box[] known = [.. words.Select(w => w.Box)];
        Shape[] all = [.. ShapeFinder.WithInner(shapes)];
        var ink = views.FindInk(Contrast, cancellation);
        ink.Add(SolidInk.Find(views, all, Contrast, cancellation));
        ink = ink.Thicken();
        ShapeEraser.Erase(ink, all.Where(s => !PhotoGrower.CanGrow(s)));
        var drawn = ink.Copy();
        (shapes, var pictures) = PhotoGrower.Grow(shapes, views, ink, known);

        List<SheetWord> found = [.. words];
        List<Photo> unread = [.. pictures];
        foreach (var amount in UnreadMinus.Find(ink, words))
        {
            found.RemoveAll(amount.Words.Contains);
            ShapeEraser.Clear(ink, amount.Place, 1);
            if (TryRead(amount.Place) is { } read && UnreadMinus.IsRead(amount, read)) found.AddRange(read);
            else unread.Add(new(amount.Place, IsUnread: true));
        }

        // The largest first, when there are too many.
        foreach (var left in new LeftoverInk(ink, known, cancellation).Find().Where(l => !IsInReadCell(shapes, known, l.Box)).OrderByDescending(l => l.Box.Area))
        {
            cancellation.ThrowIfCancellationRequested();
            if (left.IsText && TryRead(left.Box) is { } read) found.AddRange(read);
            else unread.Add(new(left.Box, IsUnread: true));
        }
        var (inCells, others) = (unread.FindAll(p => IsInCell(shapes, p.Box)), unread.FindAll(p => !IsInCell(shapes, p.Box)));
        var (whole, wider) = CutWords.Join(found, [.. inCells, .. PictureGroups.Join(others)], drawn);
        return (UnreadPictures.Place(shapes, wider), whole);
    }

    private static bool IsInCell(IReadOnlyList<Shape> shapes, Box place) => shapes.OfType<Grid>().Any(g => g.CellAt(place) is not null);

    /// <summary>The cells without any word were looked at before.</summary>
    private static bool IsInReadCell(IReadOnlyList<Shape> shapes, Box[] known, Box place) =>
        ShapeFinder.WithInner(shapes).OfType<Grid>().Any(g => g.CellAt(place) is { } cell && !known.Any(cell.HoldsMiddleOf));

    private IReadOnlyList<SheetWord>? TryRead(Box place) =>
        ++_readings <= MostReadings && sheet.Picture.PlaceOf(place, sheet.Scale) is { } pixels && Widen(pixels) is { Width: > 0 } wider ? reader.Read(wider) : null;

    private PixelRectangle Widen(PixelRectangle place)
    {
        var (left, top) = (Math.Max(0, place.X - Around), Math.Max(0, place.Y - Around));
        var (right, bottom) = (Math.Min(sheet.Picture.Width, place.X + place.Width + Around), Math.Min(sheet.Picture.Height, place.Y + place.Height + Around));
        return new(left, top, right - left, bottom - top);
    }
}
