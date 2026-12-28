using System.Collections.Immutable;
using PrinterApp.Editing.Inspection;
using PrinterApp.Editing.Pages;

namespace PrinterApp.Editing;

/// <summary>
/// What can be done to pages, each in one step to undo. Pages are told by their identifiers; one that is gone by
/// then is left out. Files are merged with <see cref="WorkingDocument.Add"/>, and pages split away with
/// <see cref="WorkingDocument.Open(IReadOnlySet{int})"/>.
/// </summary>
public static class PageTools
{
    /// <summary>Puts pages together, in the order they have, before another one.</summary>
    /// <param name="before">At the end when null or gone. When it moves too, the pages gather where it stands.</param>
    public static void Move(this WorkingDocument document, IReadOnlySet<int> pages, int? before) => document.Edit(EditKind.Move, all =>
    {
        var target = all.FindIndex(p => p.Id == before) is var i and >= 0 ? i : all.Length;
        return [.. all.Take(target).Where(p => !IsMoved(p)), .. all.Where(IsMoved), .. all.Skip(target).Where(p => !IsMoved(p))];

        bool IsMoved(EditedPage page) => pages.Contains(page.Id);
    });

    /// <param name="quarterTurns">Clockwise; the other way when negative.</param>
    public static void Turn(this WorkingDocument document, IReadOnlySet<int> pages, int quarterTurns) =>
        document.Change(EditKind.Turn, pages, g => g.Turned(quarterTurns));

    public static void Delete(this WorkingDocument document, IReadOnlySet<int> pages) =>
        document.Edit(EditKind.Delete, all => all.RemoveAll(p => pages.Contains(p.Id)));

    /// <param name="box">On the whole page, turned as it is shown. Null to have the whole page again.</param>
    public static void Crop(this WorkingDocument document, IReadOnlySet<int> pages, CropBox? box) =>
        document.Change(EditKind.Crop, pages, g => g with { Crop = box?.BeforeTurns(g.Turns) });

    /// <param name="slant">In degrees, clockwise. It replaces the former one: 0 leaves the page as it came.</param>
    public static void Straighten(this WorkingDocument document, IReadOnlySet<int> pages, double slant) =>
        document.Change(EditKind.Straighten, pages, g => g with { Slant = slant });

    /// <summary>
    /// Straightens the pages, and cuts the photos out, as <see cref="PageInspector"/> found. A page that was changed
    /// since it was added is left alone: what its reader did comes first.
    /// </summary>
    /// <param name="findings">By the identifiers of the pages, each looked at as it was added.</param>
    public static void Tidy(this WorkingDocument document, IReadOnlyDictionary<int, PageFindings> findings) => document.Edit(EditKind.Tidy, all =>
        [.. all.Select(p => p.Geometry == PageGeometry.AsIs && findings.TryGetValue(p.Id, out var found) ? p with { Geometry = Follow(found) } : p)]);

    private static PageGeometry Follow(PageFindings found) => new() { Slant = found.Slant, Crop = found.IsPicture ? found.Content : null };

    private static void Change(this WorkingDocument document, EditKind kind, IReadOnlySet<int> pages, Func<PageGeometry, PageGeometry> change) =>
        document.Edit(kind, all => [.. all.Select(p => pages.Contains(p.Id) ? p with { Geometry = change(p.Geometry) } : p)]);

    private static int FindIndex(this ImmutableArray<EditedPage> pages, Func<EditedPage, bool> match)
    {
        for (var i = 0; i < pages.Length; i++) if (match(pages[i])) return i;
        return -1;
    }
}
