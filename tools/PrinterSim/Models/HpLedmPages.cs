using System.Text;
using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The recorded pages of the embedded web server of the HP printer, for reading only.</summary>
internal static class HpLedmPages
{
    private const string Status = "/DevMgmt/ProductStatusDyn.xml", Consumables = "/DevMgmt/ConsumableConfigDyn.xml";

    private static readonly Dictionary<string, string> Files = new()
    {
        // These addresses are written in the recordings themselves, or known from the use of LEDM.
        ["/DevMgmt/DiscoveryTree.xml"] = "DiscoveryTree.xml",
        [Consumables] = "ConsumableConfigDyn.xml",
        ["/DevMgmt/ConsumableConfigCap.xml"] = "ConsumableConfigCap.xml",
        ["/DevMgmt/MediaHandlingDyn.xml"] = "MediaHandlingDyn.xml",
        ["/DevMgmt/NetAppsDyn.xml"] = "NetAppsDyn.xml",
        ["/DevMgmt/PrintConfigDyn.xml"] = "PrintConfigDyn.xml",
        ["/DevMgmt/ProductConfigDyn.xml"] = "ProductConfigDyn.xml",
        [Status] = "ProductStatusDyn.xml",
        ["/DevMgmt/ProductStatusCap.xml"] = "ProductStatusCap.xml",
        ["/DevMgmt/ProductUsageDyn.xml"] = "ProductUsageDyn.xml",
        ["/IoMgmt/Adapters"] = "Adapters.xml",
        // Assumed: the recordings kept the name of these files, not the address they came from.
        ["/Copy/CopyCap.xml"] = "CopyCap.xml",
        ["/DevMgmt/InternalPrintCap.xml"] = "InternalPrintCap.xml",
        ["/FirmwareUpdate/WebFWUpdate/Config"] = "WebFWUpdateConfig.xml",
        ["/FirmwareUpdate/WebFWUpdate/State"] = "WebFWUpdateState.xml",
        ["/WalkupScanToComp/WalkupScanToCompCaps"] = "WalkupScanToCompCaps.xml",
        ["/WalkupScanToComp/WalkupScanToCompDestinations"] = "WalkupScanToCompDestinations.xml",
        ["/ePrint/ePrintConfigDyn.xml"] = "ePrintConfigDyn.xml",
    };

    public static IReadOnlyCollection<string> Paths => Files.Keys;

    /// <returns>Null if the path is not one of these pages.</returns>
    public static HttpResponse? Answer(HttpRequest request, Scenario scenario, int port)
    {
        if (!Files.TryGetValue(request.Path, out var file)) return null;
        if (!request.IsRead) return HttpResponse.MethodNotAllowed("GET, HEAD");
        if (scenario == Scenario.InkLow && (request.Path is Status or Consumables))
            file = file.Replace(".xml", ".ink-very-low.xml", StringComparison.Ordinal);
        var page = Recordings.Relocate(Recordings.ReadText($"hp/ledm/{file}"), port);
        if (request.Path == Status && Category(scenario) is { } category) page = WithCategory(page, category);
        return HttpResponse.Content("text/xml", Encoding.UTF8.GetBytes(page));
    }

    // Made up: these categories are in ProductStatusCap, but the whole page was not recorded.
    private static string? Category(Scenario scenario) =>
        scenario == Scenario.TrayEmpty ? "trayEmptyOrOpen" : scenario == Scenario.Jam ? "jamInPrinter" : scenario == Scenario.FeederMisfeed ? "scannerAdfMispick" : scenario == Scenario.Busy ? "processing" : null;

    private static string WithCategory(string page, string category) => page.Insert(
        page.IndexOf("<psdyn:Status>", StringComparison.Ordinal),
        $"<psdyn:Status>\r\n\t\t<pscat:StatusCategory>{category}</pscat:StatusCategory>\r\n\t</psdyn:Status>\r\n\t");
}
