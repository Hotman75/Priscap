using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>Reads again the cells that have ink and no word. A cell that cannot be read keeps its picture.</summary>
internal sealed class CellReader(Sheet sheet, PlaceReader reader)
{
    /// <summary>In pixels of the picture, around the text.</summary>
    private const int Margin = 12;

    /// <summary>For a page. Reading all the cells of a very large table would only take time.</summary>
    private const int MostReadings = 400;

    /// <summary>In CSS pixels, around a word that is known.</summary>
    private const double Around = 2;

    private readonly List<SheetWord> _found = [];
    private int _readings;

    /// <returns>The same shapes, their grids knowing the cells left unread, and the words that were found.</returns>
    public (IReadOnlyList<Shape> Shapes, IReadOnlyList<SheetWord> Words) Read(IReadOnlyList<Shape> shapes)
    {
        Box[] photos = [.. shapes.OfType<Photo>().Select(p => p.Box)];
        Shape[] read = [.. shapes.Select(s => s is Grid grid ? grid with { Unread = FindUnread(grid, photos) } : s)];
        return (read, _found);
    }

    private Box[] FindUnread(Grid grid, Box[] photos)
    {
        var inked = Cells(grid).Where(IsUnread).Select(c => FindInk(c, photos)).OfType<PixelRectangle>();
        return [.. inked.Where(p => !TryRead(p)).Select(ToSheet)];
    }

    private static IEnumerable<Box> Cells(Grid grid) =>
        from row in grid.Rows.Zip(grid.Rows.Skip(1))
        from column in grid.Columns.Zip(grid.Columns.Skip(1))
        select Box.Between(column.First, row.First, column.Second, row.Second);

    private bool IsUnread(Box cell) => !sheet.Words.Any(w => cell.HoldsMiddleOf(w.Box));

    /// <returns>Null when the cell is empty, or when it has nothing but a photo.</returns>
    private PixelRectangle? FindInk(Box cell, Box[] photos)
    {
        if (sheet.Picture.PlaceOf(Box.Between(cell.X + 3, cell.Y + 3, cell.Right - 3, cell.Bottom - 3), sheet.Scale) is not { } place) return null;
        // The text of a cell may go on over the next one.
        Box[] known = [.. sheet.Words.Select(w => w.Box).Concat(photos).Select(ToPicture).Where(k => k.X < place.X + place.Width && k.Right > place.X && k.Y < place.Y + place.Height && k.Bottom > place.Y)];
        var behind = MainShade.Of(sheet.Picture.Cut(place).Pixels.Span, 16);
        var (left, top, right, bottom, count) = (int.MaxValue, int.MaxValue, 0, 0, 0);
        for (var y = place.Y; y < place.Y + place.Height; y++)
        {
            for (var x = place.X; x < place.X + place.Width; x++)
            {
                if (sheet.Picture.At(x, y).Apart(behind) <= 90 || known.Any(k => k.X <= x && k.Right >= x && k.Y <= y && k.Bottom >= y)) continue;
                (left, top, right, bottom, count) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y), count + 1);
            }
        }
        if (count < 20) return null;
        (left, top) = (Math.Max(place.X, left - Margin), Math.Max(place.Y, top - Margin));
        (right, bottom) = (Math.Min(place.X + place.Width, right + Margin + 1), Math.Min(place.Y + place.Height, bottom + Margin + 1));
        return new(left, top, right - left, bottom - top);
    }

    private bool TryRead(PixelRectangle place)
    {
        if (++_readings > MostReadings || reader.Read(place) is not { } words) return false;
        _found.AddRange(words);
        return true;
    }

    private Box ToPicture(Box word) =>
        Box.Between((word.X - Around) * sheet.Scale, (word.Y - Around) * sheet.Scale, (word.Right + Around) * sheet.Scale, (word.Bottom + Around) * sheet.Scale);

    private Box ToSheet(PixelRectangle place) => new(place.X / sheet.Scale, place.Y / sheet.Scale, place.Width / sheet.Scale, place.Height / sheet.Scale);
}
