using PrinterApp.App.Troubleshooting;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Buying;

/// <summary>
/// The official pages where a maker helps to find a cartridge. Only pages that were opened and read, and that let the country be chosen,
/// go to the one of the visitor or say which one they are for. None of them pays for a visit.
/// </summary>
internal static class MakerSites
{
    private static readonly (string Brand, string Maker, string Page)[] Known =
    [
        ("Brother", "Brother", "https://support.brother.com/"),
        // Goes to the store of the country, whose menu has the ink finder.
        ("Canon", "Canon", "https://www.canon-europe.com/store/"),
        ("Epson", "Epson", "https://www.epson.eu/inkfinder"),
        // Goes to the site of the country, which has its cartridges on the first page. The addresses further down change too often.
        ("HP", "HP", "https://www.hp.com/"),
        ("Hewlett-Packard", "HP", "https://www.hp.com/"),
        ("Lexmark", "Lexmark", "https://www.lexmark.com/en_us/supplies-and-parts/printer-supplies-finder.html"),
        ("Ricoh", "Ricoh", "https://www.ricoh-usa.com/en/products/supplies"),
        ("Xerox", "Xerox", "https://www.shop.xerox.com/supplies-accessories"),
    ];

    /// <param name="model">As the printer gives it, with the name of its maker. Null when it is not known.</param>
    public static (MakerSite Site, Uri Page)? Of(string? model)
    {
        if (model is null) return null;
        foreach (var (brand, maker, page) in Known)
        {
            if (!ModelName.IsIn(model, brand)) continue;
            return (new(maker, Searched(model, maker)), new(page));
        }
        return null;
    }

    private static string Searched(string model, string maker)
    {
        var words = model.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Known.Any(k => k.Maker == maker && w.Equals(k.Brand, StringComparison.OrdinalIgnoreCase))).ToList();
        if (words is [.., var last] && words.Count > 1 && last.Equals("series", StringComparison.OrdinalIgnoreCase)) words.RemoveAt(words.Count - 1);
        return words.Count > 0 ? string.Join(' ', words) : model;
    }
}
