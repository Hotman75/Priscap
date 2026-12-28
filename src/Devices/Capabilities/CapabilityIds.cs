namespace PrinterApp.Devices.Capabilities;

/// <summary>Kept in files: a name never changes and never gets another meaning.</summary>
public static class CapabilityIds
{
    public const string PrintFormats = "print.formats";
    public const string PrintPaperSizes = "print.paper-sizes";
    public const string PrintPaperTypes = "print.paper-types";
    public const string PrintTrays = "print.trays";
    public const string PrintOutputBins = "print.output-bins";
    public const string PrintSides = "print.sides";
    public const string PrintColorModes = "print.color-modes";

    /// <summary>"draft", "normal", "high".</summary>
    public const string PrintQualities = "print.qualities";
    public const string PrintResolutions = "print.resolutions";
    public const string PrintCopies = "print.copies";
    public const string PrintScaling = "print.scaling";
    public const string PrintPageRanges = "print.page-ranges";

    /// <summary>In hundredths of a millimeter. 0 means that borderless pages exist.</summary>
    public const string PrintMarginLeft = "print.margin-left";
    public const string PrintMarginRight = "print.margin-right";
    public const string PrintMarginTop = "print.margin-top";
    public const string PrintMarginBottom = "print.margin-bottom";

    /// <summary>In pages per minute.</summary>
    public const string PrintSpeed = "print.speed";
    public const string PrintSpeedColor = "print.speed-color";

    public const string PrintRasterTypes = "print.raster-types";
    public const string PrintRasterResolutions = "print.raster-resolutions";

    /// <summary>How the back of a two-sided sheet has to be turned.</summary>
    public const string PrintRasterBack = "print.raster-back";
    public const string PrintAppleRaster = "print.apple-raster";

    /// <summary>Trials with real pages: does it work? No printer announces them.</summary>
    public const string PrintBlackInkOnly = "print.black-ink-only";
    public const string PrintColorInksOnly = "print.color-inks-only";

    /// <summary>The numbers of the IPP operations.</summary>
    public const string IppOperations = "ipp.operations";
    public const string IppVersions = "ipp.versions";

    /// <summary>"display", "sound", "flash"...</summary>
    public const string IdentifyActions = "device.identify-actions";

    /// <summary>The version of eSCL.</summary>
    public const string ScanVersion = "scan.version";

    /// <summary>"glass", "feeder", "feeder-two-sided".</summary>
    public const string ScanSources = "scan.sources";

    /// <summary>In sheets.</summary>
    public const string ScanFeederCapacity = "scan.feeder-capacity";

    public static string ScanResolutions(string source) => $"scan.{source}.resolutions";

    public static string ScanColorModes(string source) => $"scan.{source}.color-modes";

    public static string ScanFormats(string source) => $"scan.{source}.formats";

    public static string ScanIntents(string source) => $"scan.{source}.intents";

    /// <summary>Largest width and height, in 300ths of an inch.</summary>
    public static string ScanArea(string source) => $"scan.{source}.area";
}
