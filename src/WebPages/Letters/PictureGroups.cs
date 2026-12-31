using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Letters;

/// <summary>Joins the pictures that are near each other when a page has too many of them: grain, dust or a drawing in many pieces.</summary>
internal static class PictureGroups
{
    /// <summary>More than the lines of a page that nothing could read.</summary>
    private const int Most = 100;

    /// <summary>In CSS pixels: how near they have to be, at first.</summary>
    private const double Nearest = 8;

    public static IReadOnlyList<Photo> Join(IReadOnlyList<Photo> pictures)
    {
        List<Box> boxes = [.. pictures.Select(p => p.Box)];
        if (boxes.Count <= Most) return pictures;
        for (var near = Nearest; boxes.Count > Most; near *= 2) boxes = Join(boxes, near);
        return [.. boxes.Select(b => new Photo(b, IsUnread: true))];
    }

    private static List<Box> Join(List<Box> boxes, double near)
    {
        List<Box> joined = [];
        foreach (var box in boxes.OrderBy(b => b.Y))
        {
            var whole = box;
            // The larger it becomes, the more of the others it reaches.
            while (joined.FindIndex(j => j.Touches(whole, near)) is >= 0 and var i)
            {
                whole = Box.Around([whole, joined[i]]);
                joined.RemoveAt(i);
            }
            joined.Add(whole);
        }
        return joined;
    }
}
