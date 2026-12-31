using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Export;
using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Sheets;

/// <summary>Makes the sheet of a page, and moves its words along.</summary>
internal static class SheetReader
{
    /// <summary>In pixels per inch. More would take longer without showing more.</summary>
    private const int Resolution = 300;

    /// <summary>Less moves the end of a line by less than its thickness.</summary>
    private const double LeastLean = 0.001;

    /// <exception cref="DocumentException">The page cannot be drawn.</exception>
    public static Sheet Read(IOpenDocument document, int page, IReadOnlyList<PageWord> words, CancellationToken cancellation)
    {
        var (picture, _) = PageDrawing.Draw(document, page, Resolution, cancellation);
        // Without a word, a line that goes down may be the arm of somebody in a drawing.
        var lean = words.Count > 0 ? SheetLean.Find(picture, cancellation) : 0;
        var turn = Matrix3x2.Identity;
        if (Math.Abs(lean) > LeastLean)
        {
            turn = Matrix3x2.CreateRotation((float)-Math.Atan(lean), new(picture.Width / 2f, picture.Height / 2f));
            picture = DrawTurned(document, page, picture, turn, cancellation);
        }
        var (width, height) = SheetScale.Choose(document.GetPageSize(page), picture, words);
        var toSheet = Matrix3x2.CreateScale(picture.Width, picture.Height) * turn * Matrix3x2.CreateScale((float)width / picture.Width);
        return new(PaperWhitening.Apply(picture, hasWords: words.Count > 0), width, height, [.. words.Select(w => Move(w, toSheet)).Where(w => w.Text.Length > 0)]);
    }

    /// <summary>From the document again, rather than from its picture: nothing is blurred twice.</summary>
    private static PixelImage DrawTurned(IOpenDocument document, int page, PixelImage straight, Matrix3x2 turn, CancellationToken cancellation)
    {
        var size = document.GetPageSize(page);
        var picture = PixelImage.Create(straight.Width, straight.Height, PixelFormat.Rgb24);
        picture.Pixels.Span.Fill(byte.MaxValue);
        var toPicture = Matrix3x2.CreateScale((float)(picture.Width / size.Width), (float)(picture.Height / size.Height)) * turn;
        document.DrawPage(page, picture, toPicture, new(0, 0, picture.Width, picture.Height), cancellation);
        return picture;
    }

    private static SheetWord Move(PageWord word, Matrix3x2 toSheet)
    {
        var (start, end, top) = (At(word.Start.X, word.Start.Y), At(word.End.X, word.End.Y), At(word.Top.X, word.Top.Y));
        var last = end + top - start;
        var (left, right) = (Math.Min(Math.Min(start.X, end.X), Math.Min(top.X, last.X)), Math.Max(Math.Max(start.X, end.X), Math.Max(top.X, last.X)));
        var (highest, lowest) = (Math.Min(Math.Min(start.Y, end.Y), Math.Min(top.Y, last.Y)), Math.Max(Math.Max(start.Y, end.Y), Math.Max(top.Y, last.Y)));
        double? dot = word.Dot is { } x ? At(x, word.Start.Y).X : null;
        return new(word.Text, Box.Between(left, highest, right, lowest), word.IsFollowedBySpace, dot);

        Vector2 At(double x, double y) => Vector2.Transform(new((float)x, (float)y), toSheet);
    }
}
