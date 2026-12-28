using PrinterApp.Ipp.Wire;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Recipes;

/// <summary>Reads what a printer says it will leave aside.</summary>
internal static class IgnoredSettings
{
    public static IReadOnlyList<PrintSetting> Read(IppAttributes unsupported)
    {
        var found = new SortedSet<PrintSetting>();
        foreach (var (name, values) in unsupported)
        {
            var members = name == "media-col" ? values.Where(v => v.Members is { Count: > 0 }).SelectMany(v => v.Members!).ToList() : [];
            if (members.Count == 0) found.Add(Setting(name));
            foreach (var member in members) found.Add(Setting(member.Name));
        }
        return [.. found];
    }

    private static PrintSetting Setting(string attribute) => attribute switch
    {
        "copies" or "multiple-document-handling" => PrintSetting.Copies,
        "sides" => PrintSetting.Sides,
        "media" or "media-col" or "media-size" or "media-size-name" => PrintSetting.PaperSize,
        "media-type" => PrintSetting.PaperType,
        "media-source" => PrintSetting.Tray,
        "media-left-margin" or "media-right-margin" or "media-top-margin" or "media-bottom-margin" => PrintSetting.Margins,
        "print-quality" => PrintSetting.Quality,
        "print-color-mode" => PrintSetting.Color,
        "printer-resolution" => PrintSetting.Resolution,
        _ => PrintSetting.Other,
    };
}
