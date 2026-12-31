using PrinterApp.TextEdit;
using SkiaSharp;

namespace PrinterApp.WebPages.Letters;

/// <summary>A font that most computers and phones have, or have one like it.</summary>
/// <param name="Families">As a style sheet names it, with what replaces it elsewhere.</param>
/// <param name="Regular">Upright, as the bold one.</param>
/// <param name="Bold">Null when this computer has none, as for the two others.</param>
internal sealed record WebFont(string Families, SKTypeface Regular, SKTypeface? Bold, SKTypeface? Italic = null, SKTypeface? BoldItalic = null)
{
    private static readonly (string Name, string Families)[] Usual =
    [
        ("Arial", "Arial, Helvetica, sans-serif"), ("Times New Roman", "\"Times New Roman\", Times, serif"), ("Georgia", "Georgia, serif"),
        ("Verdana", "Verdana, sans-serif"), ("Calibri", "Calibri, Carlito, sans-serif"), ("Segoe UI", "\"Segoe UI\", system-ui, sans-serif"),
        ("Tahoma", "Tahoma, sans-serif"), ("Trebuchet MS", "\"Trebuchet MS\", sans-serif"),
    ];

    private static readonly Lazy<IReadOnlyList<WebFont>> Loaded = new(() => Load([.. Usual.Select(u => u.Name)]));

    /// <summary>Those of this computer. Never empty.</summary>
    public static IReadOnlyList<WebFont> Installed => Loaded.Value;

    /// <returns>Null when this computer has none.</returns>
    public SKTypeface? Find(bool isBold, bool isItalic) => (isBold, isItalic) switch { (false, false) => Regular, (true, false) => Bold, (false, true) => Italic, _ => BoldItalic };

    /// <param name="names">Those that may be used, among the usual ones.</param>
    internal static IReadOnlyList<WebFont> Load(IReadOnlyList<string> names)
    {
        List<WebFont> fonts = [];
        foreach (var (name, styles) in new FontCatalog(names).Families)
        {
            if (Find(false, false) is { } regular) fonts.Add(new(Usual.First(u => u.Name == name).Families, regular, Find(true, false), Find(false, true), Find(true, true)));

            SKTypeface? Find(bool isBold, bool isItalic) => styles.FirstOrDefault(s => s.FontWeight >= 600 == isBold && s.FontSlant != SKFontStyleSlant.Upright == isItalic);
        }
        // Without any of them, the letters of another font still give the sizes.
        return fonts.Count > 0 ? fonts : [new(Usual[0].Families, SKTypeface.Default, null)];
    }
}
