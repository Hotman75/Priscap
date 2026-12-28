using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Reading;

/// <summary>The pages that may be read: descriptions and states, nothing that starts an action.</summary>
internal static partial class RecordedPaths
{
    /// <summary>Embedded web server of HP printers. A printer that does not have a page answers 404.</summary>
    public static readonly IReadOnlyList<string> Web =
    [
        "/DevMgmt/DiscoveryTree.xml",
        "/DevMgmt/ConsumableConfigCap.xml", "/DevMgmt/ConsumableConfigDyn.xml",
        "/DevMgmt/InternalPrintCap.xml",
        "/DevMgmt/MediaCap.xml", "/DevMgmt/MediaDyn.xml", "/DevMgmt/MediaHandlingCap.xml", "/DevMgmt/MediaHandlingDyn.xml",
        "/DevMgmt/NetAppsCap.xml", "/DevMgmt/NetAppsDyn.xml",
        "/DevMgmt/PrintConfigCap.xml", "/DevMgmt/PrintConfigDyn.xml",
        "/DevMgmt/ProductConfigCap.xml", "/DevMgmt/ProductConfigDyn.xml",
        "/DevMgmt/ProductStatusCap.xml", "/DevMgmt/ProductStatusDyn.xml",
        "/DevMgmt/ProductUsageCap.xml", "/DevMgmt/ProductUsageDyn.xml",
        "/Copy/CopyCap.xml",
        "/ePrint/ePrintConfigDyn.xml",
        "/FirmwareUpdate/WebFWUpdate/Config", "/FirmwareUpdate/WebFWUpdate/State",
        "/IoMgmt/Adapters",
        "/WalkupScanToComp/WalkupScanToCompCaps", "/WalkupScanToComp/WalkupScanToCompDestinations",
    ];

    public static readonly IReadOnlyList<string> Scanner = ["/eSCL/ScannerCapabilities", "/eSCL/ScannerStatus"];

    [GeneratedRegex(@"^(?:/[A-Za-z0-9_-]+)+\.xml\z")]
    private static partial Regex XmlPage();

    /// <summary>One of these, or another XML page. No query: some web servers act on them.</summary>
    public static bool IsAllowed(string path) => Web.Contains(path) || Scanner.Contains(path) || XmlPage().IsMatch(path);
}
