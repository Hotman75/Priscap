using System.Xml.Linq;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Cuts the pictures out of the page, and puts them in the file itself.</summary>
internal sealed class PictureWriter(PageContext page, CancellationToken cancellation)
{
    /// <summary>Pixels per CSS pixel: as many as a good screen shows.</summary>
    private const double Fineness = 2;

    private const int Quality = 86;

    /// <param name="reach">Null when the picture takes all the width there is.</param>
    public XElement? Write(Picture picture, Reach? reach, double? above)
    {
        var side = reach is { } column ? PassageWriter.AlignmentOf(picture.Box, column) : null;
        var isNarrow = picture.IsUnread || side is not null || reach?.IndentStyle is not null || reach is { } r && r.Width - picture.Box.Width > 24;
        var hasText = picture.Lines.Count > 0;
        (string, string?)[] place =
        [
            ("margin-top", Element.Pixels(above)),
            ("margin-inline-start", side is null ? reach?.IndentStyle : "auto"),
            ("margin-inline-end", side == "center" ? "auto" : null),
            ("max-width", isNarrow ? Element.Pixels(picture.Box.Width) : null),
        ];
        var image = Write(picture.Box, picture.IsUnread ? page.Wording.UnreadText : picture.Text,
            page.Styles.Class("photo", [.. hasText ? [] : place, ("width", "100%"), ("height", "auto")]));
        return image is null || !hasText ? image : Element.Of("div", page.Styles.Class("shown", [.. place, ("position", "relative")]), image, PictureTextWriter.Write(picture, page.Plan.IsRightToLeft));
    }

    /// <summary>A text that could not be read is shown as it is on the paper, never guessed.</summary>
    public XElement? WriteInCell(Picture picture) => Write(picture.Box, picture.IsUnread ? page.Wording.UnreadText : picture.Text, page.Styles.Class("unread", ("vertical-align", "middle")));

    /// <returns>Null when nothing of that place is on the page.</returns>
    private XElement? Write(Box place, string text, string? style)
    {
        // What was planned in a mirror is still in its place on the picture.
        var box = page.Plan.IsRightToLeft ? place.Mirror(page.Plan.Sheet.Width) : place;
        // The edge is mixed with what is around.
        var inside = Box.Between(box.X + 1, box.Y + 1, box.Right - 1, box.Bottom - 1);
        if (page.Plan.Sheet.Picture.PlaceOf(inside, page.Plan.Sheet.Scale) is not { } pixels) return null;
        return Element.Void("img", style,
            Element.Attribute("width", box.Width), Element.Attribute("height", box.Height), Element.Attribute("alt", text),
            new("src", "data:image/jpeg;base64," + Convert.ToBase64String(Encode(pixels))));
    }

    private byte[] Encode(PixelRectangle place)
    {
        cancellation.ThrowIfCancellationRequested();
        var sheet = page.Plan.Sheet;
        var part = sheet.Picture.Cut(place);
        var smaller = Math.Min(1, Fineness / sheet.Scale);
        if (smaller < 1) part = AreaResampler.Resize(part, Math.Max(1, (int)Math.Round(part.Width * smaller)), Math.Max(1, (int)Math.Round(part.Height * smaller)), cancellation);
        var file = new MemoryStream();
        JpegEncoder.Encode(part, new((int)Math.Round(96 * sheet.Scale * smaller), Quality, JpegContent.Photo), file);
        return file.ToArray();
    }
}
