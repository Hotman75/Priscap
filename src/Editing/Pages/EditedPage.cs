using System.Collections.Immutable;

namespace PrinterApp.Editing.Pages;

/// <param name="Id">Never given twice in a document, even after an undo.</param>
/// <param name="Source">The file it comes from, by its place in the document.</param>
/// <param name="SourcePage">In that file, from zero.</param>
public sealed record EditedPage(int Id, int Source, int SourcePage, PageGeometry Geometry)
{
    /// <summary>What was laid over the page, the latest on top.</summary>
    public ImmutableArray<PagePatch> Patches { get; init; } = [];
}
