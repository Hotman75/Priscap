using PrinterApp.Ipp.Wire;

namespace PrinterApp.Devices.Capabilities;

/// <summary>Turns the attributes of a printer into capabilities. Only those listed here are read: the others may be private.</summary>
internal static class IppCapabilities
{
    private const string Firmware = "printer-firmware-string-version", Qualities = "print-quality-supported";

    private static readonly (string Id, string Attribute)[] Known =
    [
        (CapabilityIds.PrintFormats, "document-format-supported"),
        (CapabilityIds.PrintPaperSizes, "media-supported"),
        (CapabilityIds.PrintPaperTypes, "media-type-supported"),
        (CapabilityIds.PrintTrays, "media-source-supported"),
        (CapabilityIds.PrintOutputBins, "output-bin-supported"),
        (CapabilityIds.PrintSides, "sides-supported"),
        (CapabilityIds.PrintColorModes, "print-color-mode-supported"),
        (CapabilityIds.PrintQualities, Qualities),
        (CapabilityIds.PrintResolutions, "printer-resolution-supported"),
        (CapabilityIds.PrintCopies, "copies-supported"),
        (CapabilityIds.PrintScaling, "print-scaling-supported"),
        (CapabilityIds.PrintPageRanges, "page-ranges-supported"),
        (CapabilityIds.PrintMarginLeft, "media-left-margin-supported"),
        (CapabilityIds.PrintMarginRight, "media-right-margin-supported"),
        (CapabilityIds.PrintMarginTop, "media-top-margin-supported"),
        (CapabilityIds.PrintMarginBottom, "media-bottom-margin-supported"),
        (CapabilityIds.PrintSpeed, "pages-per-minute"),
        (CapabilityIds.PrintSpeedColor, "pages-per-minute-color"),
        (CapabilityIds.PrintRasterTypes, "pwg-raster-document-type-supported"),
        (CapabilityIds.PrintRasterResolutions, "pwg-raster-document-resolution-supported"),
        (CapabilityIds.PrintRasterBack, "pwg-raster-document-sheet-back"),
        (CapabilityIds.PrintAppleRaster, "urf-supported"),
        (CapabilityIds.IppOperations, "operations-supported"),
        (CapabilityIds.IppVersions, "ipp-versions-supported"),
        (CapabilityIds.IdentifyActions, "identify-actions-supported"),
    ];

    public static IReadOnlyList<string> Attributes { get; } = [Firmware, .. Known.Select(k => k.Attribute)];

    public static IReadOnlyList<Capability> Read(IppAttributes printer, DateTimeOffset seenAt)
    {
        var writer = new CapabilityWriter(CapabilitySource.Ipp, seenAt, printer.TryGetFirst(Firmware, out var firmware) ? firmware.AsText() : null);
        foreach (var (id, attribute) in Known)
            writer.Add(id, printer[attribute].Where(v => !v.IsOutOfBand && v.Members is null).Select(v => attribute == Qualities ? Quality(v) : v.ToString()));
        return writer.Capabilities;
    }

    private static string? Quality(IppValue value) => value.AsInteger() switch
    {
        3 => "draft",
        4 => "normal",
        5 => "high",
        _ => null,
    };
}
