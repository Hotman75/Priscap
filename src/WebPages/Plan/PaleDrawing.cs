using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>A drawing made with a light pencil. On a page of text, ink that light is the back of the sheet, seen through the paper.</summary>
internal static class PaleDrawing
{
    private const double Contrast = 30;

    /// <summary>In fine pixels. Smaller, it is the grain of the paper.</summary>
    private const int LeastSide = 5;

    /// <summary>What stays around it.</summary>
    private const int Around = 6;

    /// <returns>All of it as one picture. Null for a blank page.</returns>
    public static Picture? Find(SheetViews views, CancellationToken cancellation)
    {
        var parts = new Blobs(views.FindInk(Contrast, cancellation).Thicken()).All.Where(b => Math.Max(b.Width, b.Height) >= LeastSide).ToArray();
        if (parts.Length == 0) return null;
        // Two fine pixels for each one of the sheet.
        return new(Box.Between(
            Math.Max(0, parts.Min(b => b.X) / 2.0 - Around), Math.Max(0, parts.Min(b => b.Y) / 2.0 - Around),
            Math.Min(views.Colors.Width, parts.Max(b => b.X + b.Width) / 2.0 + Around), Math.Min(views.Colors.Height, parts.Max(b => b.Y + b.Height) / 2.0 + Around)), "", IsUnread: false);
    }
}
