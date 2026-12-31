using PrinterApp.Editing;
using PrinterApp.Editing.Inspection;
using PrinterApp.Editing.Pages;

namespace PrinterApp.App.Work;

/// <summary>
/// Finds how to straighten the pages of a document that are still askew, for example those of a copy. Words are read
/// badly on them, and boxes are not seen. The document itself is left as it is.
/// </summary>
internal static class StraightPages
{
    /// <exception cref="Documents.DocumentException">A page cannot be drawn.</exception>
    public static IReadOnlyList<EditedPage> Of(WorkingDocument document, IReadOnlyList<EditedPage> pages, CancellationToken cancellation)
    {
        using var open = document.Open(pages);
        return [.. pages.Select((page, i) =>
        {
            cancellation.ThrowIfCancellationRequested();
            // A crop was drawn on the page as it stood: it would no longer hold the same part.
            if (page.Geometry.Crop is not null) return page;
            var slant = page.Geometry.Slant + PageInspector.Inspect(open, i, mayBeStuck: false, cancellation).Slant;
            return Math.Abs(slant) > PageGeometry.LargestSlant ? page : page with { Geometry = page.Geometry with { Slant = slant } };
        })];
    }
}
