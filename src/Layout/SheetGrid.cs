using PrinterApp.Documents;

namespace PrinterApp.Layout;

/// <summary>How the pages share a side, as the reader holds it.</summary>
/// <param name="Turned">The reader turns the sheet by a quarter: its width is the height of the sheet as fed.</param>
internal readonly record struct SheetGrid(int Columns, int Rows, bool Turned)
{
    /// <summary>White between two pages.</summary>
    public const double Gap = 9;

    /// <summary>The grid where the page is the largest. Null when the sheet has no room for so many pages.</summary>
    public static SheetGrid? Best(int pages, PageSize page, Area printable, PageOrientation orientation, bool sheetIsLandscape)
    {
        SheetGrid? best = null;
        var bestScale = 0.0;
        foreach (var turned in new[] { false, true })
        {
            if (orientation != PageOrientation.Automatic && (orientation == PageOrientation.Landscape) != (sheetIsLandscape ^ turned)) continue;
            for (var columns = 1; columns <= pages; columns++)
            {
                if (pages % columns != 0) continue;
                var grid = new SheetGrid(columns, pages / columns, turned);
                var (width, height) = grid.CellSize(printable);
                var scale = Math.Min(width / page.Width, height / page.Height);
                // Not above zero: the white between the pages takes all the room. On a tie, the sheet stays upright.
                if (scale <= bestScale * (1 + 1e-6)) continue;
                (best, bestScale) = (grid, scale);
            }
        }
        return best;
    }

    public (double Width, double Height) CellSize(Area printable)
    {
        var (width, height) = Turned ? (printable.Height, printable.Width) : (printable.Width, printable.Height);
        return ((width - Gap * (Columns - 1)) / Columns, (height - Gap * (Rows - 1)) / Rows);
    }

    /// <summary>In the order of reading, from the corner of the printable area as the reader sees it.</summary>
    public Area Cell(int index, Area printable)
    {
        var (width, height) = CellSize(printable);
        return new(index % Columns * (width + Gap), index / Columns * (height + Gap), width, height);
    }
}
