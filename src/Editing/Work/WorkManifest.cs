using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;

namespace PrinterApp.Editing.Work;

/// <summary>What is needed to find a document again after a crash. The steps to undo are not kept.</summary>
internal sealed record WorkManifest(string Name, DateTimeOffset Changed, IReadOnlyList<WorkManifest.File> Files, IReadOnlyList<WorkManifest.Page> Pages)
{
    public const int Version = 1;

    /// <param name="Sizes">In points, one per page: known without opening the file.</param>
    /// <param name="IsProtected">Its password was asked for. It is not kept: it will be asked again.</param>
    internal sealed record File(string Name, bool IsProtected, IReadOnlyList<Size> Sizes);

    internal sealed record Size(double Width, double Height);

    /// <param name="Patches">Absent from what was written before there were any.</param>
    internal sealed record Page(int Id, int File, int Index, int Turns, double Slant, Crop? Crop, IReadOnlyList<Patch>? Patches = null);

    /// <param name="ToPage">The six numbers of the matrix, row after row.</param>
    internal sealed record Patch(int File, IReadOnlyList<float> ToPage);

    internal sealed record Crop(double Left, double Top, double Width, double Height);

    public static File Describe(WorkSource source) =>
        new(source.Name, source.IsProtected, [.. source.Sizes.Select(s => new Size(s.Width, s.Height))]);

    public static Page Describe(EditedPage page) => new(
        page.Id, page.Source, page.SourcePage, page.Geometry.Turns, page.Geometry.Slant,
        page.Geometry.Crop is { } c ? new(c.Left, c.Top, c.Width, c.Height) : null,
        page.Patches.IsEmpty ? null : [.. page.Patches.Select(p => new Patch(p.Source, [p.ToPage.M11, p.ToPage.M12, p.ToPage.M21, p.ToPage.M22, p.ToPage.M31, p.ToPage.M32]))]);

    /// <summary>The file is ours, but a disk may damage it: nothing in it is taken for granted.</summary>
    public bool IsSound()
    {
        try
        {
            return Name is not null && Files.All(IsSound) && ReadPages().Select(p => p.Id).Distinct().Count() == Pages.Count;
        }
        catch (Exception e) when (e is ArgumentException or NullReferenceException)
        {
            return false;
        }
    }

    /// <exception cref="ArgumentException">A page cannot be what is written.</exception>
    public IReadOnlyList<EditedPage> ReadPages() => [.. Pages.Select(Read)];

    private static bool IsSound(File file) =>
        file.Name.Length > 0 && file.Name == Path.GetFileName(file.Name) &&
        file.Sizes.All(s => s is { Width: > 0 and <= DocumentLimits.PageSide, Height: > 0 and <= DocumentLimits.PageSide });

    private EditedPage Read(Page page)
    {
        if (page.File < 0 || page.File >= Files.Count || page.Index < 0 || page.Index >= Files[page.File].Sizes.Count) throw new ArgumentException("There is no such page.");
        return new(page.Id, page.File, page.Index, new()
        {
            Turns = page.Turns,
            Slant = page.Slant,
            Crop = page.Crop is { } c ? new(c.Left, c.Top, c.Width, c.Height) : null,
        })
        {
            Patches = page.Patches is { } patches ? [.. patches.Select(Read)] : [],
        };
    }

    private PagePatch Read(Patch patch)
    {
        if (patch.File < 0 || patch.File >= Files.Count || Files[patch.File].Sizes.Count != 1) throw new ArgumentException("There is no such picture.");
        var m = patch.ToPage;
        if (m.Count != 6 || !m.All(float.IsFinite)) throw new ArgumentException("This is not a matrix.");
        return new(patch.File, new(m[0], m[1], m[2], m[3], m[4], m[5]));
    }
}
