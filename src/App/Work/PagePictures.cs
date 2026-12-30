using System.Numerics;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Imaging;

namespace PrinterApp.App.Work;

/// <summary>Gives each page of a working document its addresses. A picture is only drawn when the interface asks for it.</summary>
/// <param name="drawing">Shared, so that a long document does not take the whole processor.</param>
internal sealed class PagePictures(ContentStore content, SemaphoreSlim drawing)
{
    /// <summary>The longest side, in pixels: sharp in the strip on a dense screen, and in the large view of a tall one.</summary>
    private const int Small = 320, Large = 1700;
    private const double PointsPerInch = 72, MostDotsPerInch = 300;
    private const int JpegQuality = 88;

    private Dictionary<View, string> _addresses = [];

    /// <summary>The addresses of pages that are gone, or changed, stop working. Not to be called from two threads at once.</summary>
    public IReadOnlyList<WorkPage> Publish(WorkingDocument document, IReadOnlyDictionary<int, PageNote> notes)
    {
        var kept = new Dictionary<View, string>();
        var pages = document.Pages.Select(Describe).ToList();
        foreach (var (view, address) in _addresses) if (!kept.ContainsKey(view)) content.Withdraw(address);
        _addresses = kept;
        return pages;

        WorkPage Describe(EditedPage page)
        {
            var geometry = page.Geometry;
            var original = PageGeometry.AsIs with { Turns = geometry.Turns };
            using var alone = document.Open([page]);
            var size = alone.GetPageSize(0);
            var note = notes.GetValueOrDefault(page.Id);
            return new(
                page.Id, Address(page, Small), Address(page, Large), Address(page with { Geometry = geometry with { Crop = null } }, Large),
                original == geometry && page.Patches.IsEmpty ? null : Address(page with { Geometry = original, Patches = [] }, Large),
                size.Width, size.Height, Frame(geometry.Crop, geometry.Turns), geometry.Slant != 0, note is { IsBlank: true }, note is { IsStuck: true },
                note?.Slant == geometry.Slant ? Frame(note.Content, geometry.Turns) : null,
                page.Patches.Length, page.Patches.IsEmpty ? null : Address(page with { Patches = [] }, Large));
        }

        string Address(EditedPage page, int side)
        {
            var view = new View(page, side);
            if (kept.TryGetValue(view, out var address)) return address;
            return kept[view] = _addresses.GetValueOrDefault(view) ?? content.Publish(new("image/jpeg", () => Draw(document, page, side)));
        }
    }

    public void Clear()
    {
        foreach (var address in _addresses.Values) content.Withdraw(address);
        _addresses = [];
    }

    /// <summary>From the page as its source gives it to the page as it is shown.</summary>
    private static CropFrame? Frame(CropBox? box, int turns) =>
        box?.BeforeTurns((4 - turns) % 4) is { } shown ? new(shown.Left, shown.Top, shown.Width, shown.Height) : null;

    private MemoryStream Draw(WorkingDocument document, EditedPage page, int side)
    {
        drawing.Wait();
        try
        {
            using var alone = document.Open([page]);
            var size = alone.GetPageSize(0);
            var scale = Math.Min(MostDotsPerInch / PointsPerInch, side / Math.Max(size.Width, size.Height));
            var image = PixelImage.Create(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale)), PixelFormat.Rgb24);
            image.Pixels.Span.Fill(byte.MaxValue);
            alone.DrawPage(0, image, Matrix3x2.CreateScale((float)scale), new(0, 0, image.Width, image.Height));
            var picture = new MemoryStream();
            JpegEncoder.Encode(image, new(Math.Max(1, (int)Math.Round(scale * PointsPerInch)), JpegQuality), picture);
            picture.Position = 0;
            return picture;
        }
        catch (ObjectDisposedException)
        {
            // Closed while it waited for its turn: nobody looks at it any more.
            throw new BridgeException(BridgeErrorCodes.Canceled);
        }
        finally
        {
            drawing.Release();
        }
    }

    private readonly record struct View(EditedPage Page, int Side);
}
