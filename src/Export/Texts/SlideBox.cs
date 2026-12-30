namespace PrinterApp.Export.Texts;

/// <summary>A text placed on a slide. In points, from its left and from its top.</summary>
/// <param name="LineHeight">Null for a single line.</param>
/// <param name="FirstIndent">Of the first line, from the others: below zero for one that starts before them.</param>
/// <param name="Align">As the format names it.</param>
internal sealed record SlideBox(string Text, double Left, double Top, double Width, double Height, double Size, double? LineHeight, double FirstIndent, string Align, bool IsRightToLeft, bool IsBold)
{
    /// <summary>One for a paragraph, or one for each cell of a row.</summary>
    /// <param name="above">How high letters go, for a size of one.</param>
    /// <param name="room">Of the width of a text, left free after it.</param>
    public static IEnumerable<SlideBox> Of(TextParagraph paragraph, double pageWidth, double above, double room)
    {
        var place = paragraph.Place;
        if (paragraph.Parts.Count > 1)
        {
            for (var i = 0; i < paragraph.Parts.Count; i++)
            {
                var part = paragraph.Parts[i];
                var end = i + 1 < paragraph.Parts.Count ? paragraph.Parts[i + 1].At : place.Trail;
                yield return Make(part, part.At, Math.Max(end, part.At + paragraph.Size));
            }
            yield break;
        }
        // Text that wraps needs some room, or its last words would go down a line.
        var trail = place.Lines > 1 ? Math.Min(pageWidth, place.Trail + (place.Trail - place.Lead) * room) : place.Trail;
        yield return Make(paragraph.Parts[0], place.Lead, trail);

        SlideBox Make(TextPart part, double lead, double end)
        {
            var width = Math.Max(1, end - lead);
            double? line = place.Lines > 1 ? Math.Max(paragraph.LineHeight, paragraph.Size) : null;
            // Lines of a set height keep the room for the lowest letters under them.
            var top = place.Foot - (line is { } set ? set - paragraph.Size * LetterSize.Below : paragraph.Size * above);
            var height = line is { } each ? each * place.Lines : paragraph.Size * (above + LetterSize.Below);
            var align = paragraph.Side switch
            {
                TextSide.Center => "ctr",
                // The format names the sides of the slide, not those of the reading.
                TextSide.End => paragraph.IsRightToLeft ? "l" : "r",
                _ => paragraph.IsRightToLeft ? "r" : "l",
            };
            return new(part.Text, paragraph.IsRightToLeft ? pageWidth - lead - width : lead, top, width, height, paragraph.Size, line, paragraph.FirstIndent, align, paragraph.IsRightToLeft, part.IsBold);
        }
    }
}
