using SkiaSharp;

namespace PrinterApp.TextEdit;

/// <summary>The fonts documents are mostly written with, among those of this computer. Nothing is brought along.</summary>
internal sealed class FontCatalog
{
    private static readonly string[] Usual =
    [
        "Arial", "Times New Roman", "Calibri", "Cambria", "Georgia", "Verdana", "Tahoma", "Trebuchet MS", "Segoe UI", "Courier New",
        "Consolas", "Garamond", "Palatino Linotype", "Book Antiqua", "Bookman Old Style", "Century Gothic", "Century Schoolbook",
        "Franklin Gothic Book", "Gill Sans MT", "Candara", "Constantia", "Corbel", "Aptos", "Arial Narrow", "Comic Sans MS", "Helvetica",
        "Liberation Sans", "Liberation Serif", "Liberation Mono", "Carlito", "Caladea", "Noto Sans", "Noto Serif", "Open Sans", "Roboto", "Lato",
        "Yu Gothic", "MS Mincho", "Microsoft YaHei", "SimSun", "Malgun Gothic",
    ];

    private static readonly SKFontStyle[] Styles = [SKFontStyle.Normal, SKFontStyle.Bold, SKFontStyle.Italic, SKFontStyle.BoldItalic];

    private static readonly Lazy<FontCatalog> Loaded = new(() => new(Usual));

    internal FontCatalog(IEnumerable<string> families)
    {
        var installed = SKFontManager.Default.FontFamilies.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Families = [.. families.Where(installed.Contains).Select(Load).Where(f => f.Item2.Count > 0)];
    }

    /// <summary>The fonts installed since the app was started are not seen.</summary>
    public static FontCatalog Installed => Loaded.Value;

    public IReadOnlyList<(string Name, IReadOnlyList<SKTypeface> Styles)> Families { get; }

    private static (string, IReadOnlyList<SKTypeface>) Load(string family)
    {
        var faces = new List<SKTypeface>();
        foreach (var style in Styles)
        {
            // A style the family does not have gives the nearest one, already there.
            if (SKFontManager.Default.MatchFamily(family, style) is not { } face) continue;
            if (faces.Any(f => f.FontWeight == face.FontWeight && f.FontSlant == face.FontSlant)) face.Dispose();
            else faces.Add(face);
        }
        return (family, faces);
    }
}
