using System.Xml.Linq;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Puts the text of a picture over it, unseen: it can be searched, selected and copied. It grows and shrinks with the picture.</summary>
internal static class PictureTextWriter
{
    /// <param name="isRightToLeft">Whether the places are those of a page seen in a mirror.</param>
    public static XElement Write(Picture picture, bool isRightToLeft)
    {
        var box = picture.Box;
        // The picture already tells its text to those who listen to the page.
        return Element.Of("svg", "over", Element.Attribute("viewBox", $"0 0 {Element.Number(box.Width)} {Element.Number(box.Height)}"), Element.Attribute("aria-hidden", "true"),
            picture.Lines.Select(line => Element.Of("text", null,
                // Where the line starts, which is its right side in a language read from the right.
                Element.Attribute("x", isRightToLeft ? box.Right - line.Box.X : line.Box.X - box.X),
                Element.Attribute("y", line.Foot - box.Y),
                Element.Attribute("font-size", Math.Max(1, line.Size)),
                Element.Attribute("textLength", Math.Max(1, line.Box.Width)),
                Element.Attribute("lengthAdjust", "spacingAndGlyphs"),
                line.Text)));
    }
}
