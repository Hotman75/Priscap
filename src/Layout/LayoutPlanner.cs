using PrinterApp.Documents;

namespace PrinterApp.Layout;

/// <summary>Decides where each page goes. The preview and the printer follow the same plan.</summary>
public static class LayoutPlanner
{
    /// <param name="pages">Page indexes, in the order of printing. A page may come more than once.</param>
    /// <exception cref="DocumentException">A page cannot be read. The exception tells which one.</exception>
    /// <exception cref="ArgumentException">The settings make no sense, or leave no room to print.</exception>
    public static LayoutPlan Plan(IReadOnlyList<int> pages, Func<int, PageSize> sizeOf, LayoutSettings settings, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(sizeOf);
        Check(settings);
        if (pages.Count == 0) throw new ArgumentException("No page to print.", nameof(pages));

        SheetSide[] sides = settings.PagesPerSheet == 1
            ? [.. pages.Select(p => new SheetSide([Alone(p, Size(p), settings)]))]
            : Together(pages, Size, settings);

        if (!settings.TwoSided) return new(settings.Sheet, [.. sides.Select(s => new PrintedSheet(s, null))]);
        return new(settings.Sheet, [.. sides.Chunk(2).Select(s => new PrintedSheet(s[0], s.Length == 2 ? s[1] : new SheetSide([])))]);

        PageSize Size(int page)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                return sizeOf(page);
            }
            catch (DocumentException ex) when (ex.PageIndex is null)
            {
                throw DocumentException.OnPage(page, ex);
            }
        }
    }

    private static PlacedPage Alone(int index, PageSize page, LayoutSettings settings)
    {
        var sheet = settings.Sheet;
        var printable = sheet.Printable(settings.Margins);
        // A page that keeps its size is centered on the sheet, so that it lands where its author put it.
        var keepsSize = settings.Scaling is PageScaling.ActualSize or PageScaling.Custom;
        var area = keepsSize ? new Area(0, 0, sheet.Width, sheet.Height) : printable;
        var sheetIsLandscape = sheet.Width > sheet.Height;
        var turned = settings.Orientation switch
        {
            PageOrientation.Portrait => sheetIsLandscape,
            PageOrientation.Landscape => !sheetIsLandscape,
            // A square suits both ways.
            _ => page.Width != page.Height && sheet.Width != sheet.Height && page.Width > page.Height != sheetIsLandscape,
        };
        return PagePlacer.Place(index, page, area, printable, turned, settings.Scaling, settings.ScalePercent);
    }

    /// <summary>The first page chooses the grid, and every sheet keeps it: the reader does not turn the stack.</summary>
    private static SheetSide[] Together(IReadOnlyList<int> pages, Func<int, PageSize> sizeOf, LayoutSettings settings)
    {
        var sheet = settings.Sheet;
        var printable = sheet.Printable(settings.Margins);
        var grid = SheetGrid.Best(settings.PagesPerSheet, sizeOf(pages[0]), printable, settings.Orientation, sheet.Width > sheet.Height)
            ?? throw NoRoom(nameof(settings));
        return [.. pages.Chunk(settings.PagesPerSheet).Select(chunk => new SheetSide([.. chunk.Select((page, i) =>
        {
            var cell = OnSheet(grid.Cell(i, printable), printable, grid.Turned);
            return PagePlacer.Place(page, sizeOf(page), cell, cell, grid.Turned, settings.Scaling, settings.ScalePercent);
        })]))];
    }

    /// <summary>From what the reader sees to the sheet as fed.</summary>
    private static Area OnSheet(Area cell, Area printable, bool turned) => turned
        ? new(printable.Left + cell.Top, printable.Bottom - cell.Right, cell.Height, cell.Width)
        : cell with { Left = printable.Left + cell.Left, Top = printable.Top + cell.Top };

    private static void Check(LayoutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var sheet = settings.Sheet;
        if (!double.IsFinite(sheet.Width) || !double.IsFinite(sheet.Height) || !sheet.Unprintable.IsValid || !settings.Margins.IsValid)
            throw new ArgumentException("Sizes and margins are lengths.", nameof(settings));
        if (!LayoutSettings.PagesPerSheetChoices.Contains(settings.PagesPerSheet))
            throw new ArgumentException("Not a choice of pages per sheet.", nameof(settings));
        if (settings.ScalePercent is < LayoutSettings.SmallestScale or > LayoutSettings.LargestScale)
            throw new ArgumentException("The scale is out of range.", nameof(settings));
        if (sheet.Printable(settings.Margins).IsEmpty) throw NoRoom(nameof(settings));
    }

    private static ArgumentException NoRoom(string parameter) => new("The margins leave no room to print.", parameter);
}
