using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Letters;

/// <summary>Adds the pictures of what could not be read to the shapes of a page.</summary>
internal static class UnreadPictures
{
    /// <summary>In CSS pixels, around a picture: its edges are lighter than what is looked for.</summary>
    private const double Room = 2;

    /// <summary>A picture goes to the cell that it is in.</summary>
    public static IReadOnlyList<Shape> Place(IReadOnlyList<Shape> shapes, IEnumerable<Photo> pictures)
    {
        Photo[] wider = [.. pictures.Select(p => p with { Box = Box.Between(p.Box.X - Room, p.Box.Y - Room, p.Box.Right + Room, p.Box.Bottom + Room) })];
        Shape[] placed = [.. shapes.Select(s => s is Grid grid ? grid with { Unread = [.. grid.Unread, .. wider.Where(p => grid.CellAt(p.Box) is not null).Select(p => p.Box)] } : s)];
        return [.. placed, .. wider.Where(p => !placed.OfType<Grid>().Any(g => g.CellAt(p.Box) is not null))];
    }
}
