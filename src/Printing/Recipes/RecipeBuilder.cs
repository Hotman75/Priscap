using System.Globalization;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Ipp;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Recipes;

/// <summary>Chooses how to print from what the printer announces.</summary>
public static class RecipeBuilder
{
    private const int UsualResolution = 300, FineResolution = 600;

    /// <returns>Null when the printer takes none of the formats the app writes.</returns>
    public static PrintRecipe? Build(PrintSettings settings, CapabilitySet printer)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(printer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.Copies);

        var adapted = new List<PrintSetting>();
        var color = ChooseColor(settings.Color, printer);
        if (color.Color != settings.Color) adapted.Add(PrintSetting.Color);
        if (ChooseFormat(settings, color, printer) is not { } format) return null;
        // Measured with a raster page on plain paper: on photo paper, printers leave the black cartridge aside.
        if (color.Color == PrintColor.BlackInkOnly && (format == PrintFormat.Jpeg || settings.Paper.Type != PaperChoice.Plain))
            color = color with { Evidence = RecipeEvidence.Unverified };

        var sides = settings.Sides;
        // Photo paper is made to be printed on one side.
        if (sides != Sides.OneSided && (format == PrintFormat.Jpeg || settings.Paper.IsPhotographic || !Announces(CapabilityIds.PrintSides, Keyword(sides))))
        {
            sides = Sides.OneSided;
            adapted.Add(PrintSetting.Sides);
        }

        return new(
            settings with { Color = color.Color, Sides = sides },
            color,
            format,
            ChooseResolution(settings.Quality, format, printer),
            format != PrintFormat.Jpeg && (!color.IsGray || !TakesGray(format, printer)),
            Back(format, printer),
            adapted)
        {
            Announced = new(
                Sides: Values(CapabilityIds.PrintSides).Count > 0,
                Quality: Announces(CapabilityIds.PrintQualities, settings.Quality.ToString().ToLowerInvariant()),
                PaperType: Values(CapabilityIds.PrintPaperTypes).Count > 0,
                Tray: Values(CapabilityIds.PrintTrays).Count > 0,
                UnscaledPages: Announces(CapabilityIds.PrintScaling, "none")),
            MostCopies = MostCopies(Values(CapabilityIds.PrintCopies)),
            OpensJobFirst = HasOperation(IppOperation.CreateJob) && HasOperation(IppOperation.SendDocument),
        };

        IReadOnlyList<string> Values(string id) => printer[id]?.Values ?? [];
        bool Announces(string id, string value) => Values(id).Contains(value);
        bool HasOperation(IppOperation operation) => Announces(CapabilityIds.IppOperations, ((int)operation).ToString(CultureInfo.InvariantCulture));
    }

    internal static string Keyword(Sides sides) => sides switch
    {
        Sides.TwoSidedLongEdge => "two-sided-long-edge",
        Sides.TwoSidedShortEdge => "two-sided-short-edge",
        _ => "one-sided",
    };

    private static ColorRecipe ChooseColor(PrintColor wanted, CapabilitySet printer)
    {
        var recipes = ColorRecipes.For(printer);
        return recipes.FirstOrDefault(r => r.Color == wanted) ?? recipes.First(r => r.Color == PrintColor.BlackAndWhite);
    }

    private static PrintFormat? ChooseFormat(PrintSettings settings, ColorRecipe color, CapabilitySet printer)
    {
        if (color.Format is { } imposed) return imposed;
        // A picture is smaller and as good in JPEG, provided that the printer does not resize it.
        var photo = settings.Paper.IsPhotographic && settings.Sides == Sides.OneSided && !color.IsGray
            && printer[CapabilityIds.PrintScaling]?.Values.Contains("none") == true;
        PrintFormat[] preferred = photo
            ? [PrintFormat.Jpeg, PrintFormat.PwgRaster, PrintFormat.AppleRaster]
            : [PrintFormat.PwgRaster, PrintFormat.AppleRaster, PrintFormat.Jpeg];
        var taken = ColorRecipes.Formats(printer);
        foreach (var format in preferred)
        {
            if (taken.Contains(format.MimeType())) return format;
        }
        return null;
    }

    private static int ChooseResolution(PrintQuality quality, PrintFormat format, CapabilitySet printer)
    {
        if (format == PrintFormat.Jpeg) return UsualResolution;
        var offered = (format == PrintFormat.AppleRaster
            ? AppleResolutions(printer)
            : Squares(printer[CapabilityIds.PrintRasterResolutions]) is { Count: > 0 } raster ? raster : Squares(printer[CapabilityIds.PrintResolutions]))
            .Where(r => r is >= 72 and <= 1200).ToList();
        var ideal = quality == PrintQuality.High ? FineResolution : UsualResolution;
        return offered.Count == 0 ? UsualResolution : offered.MinBy(r => (Math.Abs(r - ideal), -r));
    }

    /// <summary>The values such as "600x600dpi".</summary>
    private static List<int> Squares(Capability? resolutions)
    {
        var squares = new List<int>();
        foreach (var value in resolutions?.Values ?? [])
        {
            if (!value.EndsWith("dpi", StringComparison.Ordinal)) continue;
            var sides = value[..^3].Split('x');
            if (sides.Length <= 2 && sides[0] == sides[^1] && int.TryParse(sides[0], CultureInfo.InvariantCulture, out var side)) squares.Add(side);
        }
        return squares;
    }

    /// <summary>The value such as "RS300-600".</summary>
    private static List<int> AppleResolutions(CapabilitySet printer) =>
        [.. (AppleKeyword(printer, "RS")?.Split('-') ?? []).Select(v => int.TryParse(v, CultureInfo.InvariantCulture, out var r) ? r : 0)];

    private static string? AppleKeyword(CapabilitySet printer, string prefix) =>
        printer[CapabilityIds.PrintAppleRaster]?.Values.FirstOrDefault(v => v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..];

    private static bool TakesGray(PrintFormat format, CapabilitySet printer) => format switch
    {
        PrintFormat.PwgRaster => printer[CapabilityIds.PrintRasterTypes]?.Values is not { Count: > 0 } types || types.Contains("sgray_8"),
        _ => AppleKeyword(printer, "W8") is not null,
    };

    private static SheetBack Back(PrintFormat format, CapabilitySet printer) => (format switch
    {
        PrintFormat.PwgRaster => SheetBackKeywords.FromPwg(printer[CapabilityIds.PrintRasterBack]?.Values is [var back, ..] ? back : null),
        PrintFormat.AppleRaster => SheetBackKeywords.FromUrf(printer[CapabilityIds.PrintAppleRaster]?.Values ?? []),
        _ => null,
    }) ?? SheetBack.Normal;

    /// <summary>The value is "1-99", or a single number.</summary>
    private static int MostCopies(IReadOnlyList<string> values) =>
        values is [var range, ..] && int.TryParse(range.Split('-')[^1], CultureInfo.InvariantCulture, out var most) && most > 0 ? most : 1;
}
