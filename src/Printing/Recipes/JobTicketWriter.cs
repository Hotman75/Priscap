using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Recipes;

/// <summary>Words a recipe in the attributes of IPP.</summary>
public static class JobTicketWriter
{
    private const int LongestName = 255;

    /// <param name="copies">Those the printer has to make.</param>
    public static IppJobTicket Write(PrintRecipe recipe, string? name = null, int copies = 1)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var (settings, announced) = (recipe.Settings, recipe.Announced);
        var attributes = new IppAttributes();
        if (copies > 1) attributes.Add("copies", IppValue.Integer(copies));
        if (announced.Sides) attributes.Add("sides", IppValue.Keyword(RecipeBuilder.Keyword(settings.Sides)));
        if (announced.Quality) attributes.Add("print-quality", IppValue.Enum(Quality(settings.Quality)));
        if (recipe.Color.Mode is { } mode) attributes.Add("print-color-mode", IppValue.Keyword(mode));
        // The page already has the size of the sheet.
        if (recipe.Format == PrintFormat.Jpeg && announced.UnscaledPages) attributes.Add("print-scaling", IppValue.Keyword("none"));
        attributes.Add("media-col", IppValue.Collection(Paper(settings.Paper, recipe)));
        return new() { Name = name is null ? null : Shortened(name), Attributes = attributes };
    }

    /// <summary>IPP allows 255 bytes: a longer name may have the whole job refused.</summary>
    private static string Shortened(string name)
    {
        var (bytes, length) = (0, 0);
        foreach (var rune in name.EnumerateRunes())
        {
            if ((bytes += rune.Utf8SequenceLength) > LongestName) return name[..length];
            length += rune.Utf16SequenceLength;
        }
        return name;
    }

    private static IppAttributes Paper(PaperChoice paper, PrintRecipe recipe)
    {
        var members = new IppAttributes().Add("media-size", IppValue.Collection(new IppAttributes()
            .Add("x-dimension", IppValue.Integer(paper.Width))
            .Add("y-dimension", IppValue.Integer(paper.Height))));
        if (paper.Margins is { } margins)
        {
            members.Add("media-left-margin", IppValue.Integer(margins.Left))
                .Add("media-right-margin", IppValue.Integer(margins.Right))
                .Add("media-top-margin", IppValue.Integer(margins.Top))
                .Add("media-bottom-margin", IppValue.Integer(margins.Bottom));
        }
        if (recipe.Announced.Tray && paper.Tray is { } tray) members.Add("media-source", IppValue.Keyword(tray));
        if (recipe.Announced.PaperType && recipe.Color.NamesPaperType) members.Add("media-type", IppValue.Keyword(paper.Type));
        return members;
    }

    private static int Quality(PrintQuality quality) => quality switch
    {
        PrintQuality.Draft => 3,
        PrintQuality.High => 5,
        _ => 4,
    };
}
