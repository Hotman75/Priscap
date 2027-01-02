using System.Globalization;
using System.Text;
using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The recorded pages of the embedded web server of the HP printer, and the only changes it takes.</summary>
internal static class HpLedmPages
{
    private const string Status = "/DevMgmt/ProductStatusDyn.xml", Consumables = "/DevMgmt/ConsumableConfigDyn.xml", Product = "/DevMgmt/ProductConfigDyn.xml";

    /// <summary>In minutes, as in the recorded page.</summary>
    public const int UsualSleep = 5;

    private const int RecordedSleep = 10;

    private static readonly int[] Sleeps = [UsualSleep, RecordedSleep, 15];

    /// <summary>As in the recorded page.</summary>
    public const string UsualKeySound = "soft";

    private const string RecordedKeySound = "medium";

    private static readonly string[] KeySounds = ["off", UsualKeySound, RecordedKeySound, "loud"];

    /// <summary>As in the recorded page.</summary>
    public const string UsualLanguage = "en";

    private static readonly string[] Languages = [UsualLanguage, "es", "de", "fr", "it", "pt", "nl", "da", "sv", "no", "fi", "ru", "ko", "zh-TW", "ja"];

    private static readonly Dictionary<string, string> Files = new()
    {
        // These addresses are written in the recordings themselves, or known from the use of LEDM.
        ["/DevMgmt/DiscoveryTree.xml"] = "DiscoveryTree.xml",
        [Consumables] = "ConsumableConfigDyn.xml",
        ["/DevMgmt/ConsumableConfigCap.xml"] = "ConsumableConfigCap.xml",
        ["/DevMgmt/MediaHandlingDyn.xml"] = "MediaHandlingDyn.xml",
        ["/DevMgmt/NetAppsDyn.xml"] = "NetAppsDyn.xml",
        ["/DevMgmt/PrintConfigDyn.xml"] = "PrintConfigDyn.xml",
        [Product] = "ProductConfigDyn.xml",
        ["/DevMgmt/ProductConfigCap.xml"] = "ProductConfigCap.xml",
        [Status] = "ProductStatusDyn.xml",
        ["/DevMgmt/ProductStatusCap.xml"] = "ProductStatusCap.xml",
        ["/DevMgmt/ProductUsageDyn.xml"] = "ProductUsageDyn.xml",
        ["/IoMgmt/Adapters"] = "Adapters.xml",
        ["/FirmwareUpdate/WebFWUpdate/Config"] = "WebFWUpdateConfig.xml",
        ["/ePrint/ePrintConfigDyn.xml"] = "ePrintConfigDyn.xml",
        // Assumed: the recordings kept the name of these files, not the address they came from.
        ["/Copy/CopyCap.xml"] = "CopyCap.xml",
        ["/DevMgmt/InternalPrintCap.xml"] = "InternalPrintCap.xml",
        ["/FirmwareUpdate/WebFWUpdate/State"] = "WebFWUpdateState.xml",
        ["/WalkupScanToComp/WalkupScanToCompCaps"] = "WalkupScanToCompCaps.xml",
        ["/WalkupScanToComp/WalkupScanToCompDestinations"] = "WalkupScanToCompDestinations.xml",
    };

    public static IReadOnlyCollection<string> Paths => Files.Keys;

    /// <summary>What the real one was sent, and took: to go on with the color cartridge.</summary>
    public static bool IsConfirmation(HttpRequest request, Scenario scenario) =>
        scenario == Scenario.InkLow && request is { Method: "PUT", Path: Consumables }
        && request.Body.Span.SequenceEqual(Encoding.UTF8.GetBytes(Recordings.ReadText("hp/ledm/ConsumableConfigDyn.acknowledge-request.xml")));

    /// <returns>The delay asked for, in the one form the real one was sent, and took; null for anything else.</returns>
    public static int? SleepAsked(HttpRequest request)
    {
        if (request is not { Method: "PUT", Path: Product }) return null;
        var recorded = Recordings.ReadText("hp/ledm/ProductConfigDyn.sleep-request.xml");
        foreach (var minutes in Sleeps)
        {
            if (request.Body.Span.SequenceEqual(Encoding.UTF8.GetBytes(WithSleep(recorded, RecordedSleep, minutes)))) return minutes;
        }
        return null;
    }

    /// <returns>The level asked for, in the one form the real one was sent, and took; null for anything else.</returns>
    public static string? KeySoundAsked(HttpRequest request)
    {
        if (request is not { Method: "PUT", Path: Product }) return null;
        var recorded = Recordings.ReadText("hp/ledm/ProductConfigDyn.key-sound-request.xml");
        return KeySounds.FirstOrDefault(level => request.Body.Span.SequenceEqual(Encoding.UTF8.GetBytes(WithKeySound(recorded, RecordedKeySound, level))));
    }

    /// <returns>The language asked for, in the one form the real one was sent, and took; null for anything else.</returns>
    public static string? LanguageAsked(HttpRequest request)
    {
        if (request is not { Method: "PUT", Path: Product }) return null;
        var recorded = Recordings.ReadText("hp/ledm/ProductConfigDyn.language-request.xml");
        return Languages.FirstOrDefault(language => request.Body.Span.SequenceEqual(Encoding.UTF8.GetBytes(WithLanguage(recorded, language))));
    }

    /// <returns>Null if the path is not one of these pages.</returns>
    public static HttpResponse? Answer(HttpRequest request, Scenario scenario, int port, int sleep, string keySound, string language)
    {
        if (!Files.TryGetValue(request.Path, out var file)) return null;
        if (!request.IsRead) return HttpResponse.MethodNotAllowed("GET, HEAD");
        var state = scenario == Scenario.InkLow ? ".ink-very-low.xml" : scenario == Scenario.InkConfirmed ? ".ink-acknowledged.xml" : ".xml";
        if (request.Path is Status or Consumables) file = file.Replace(".xml", state, StringComparison.Ordinal);
        var page = Recordings.Relocate(Recordings.ReadText($"hp/ledm/{file}"), port);
        if (request.Path == Status && Category(scenario) is { } category) page = WithCategory(page, category);
        if (request.Path == Product) page = WithLanguage(WithKeySound(WithSleep(page, UsualSleep, sleep), UsualKeySound, keySound), language);
        return HttpResponse.Content("text/xml", Encoding.UTF8.GetBytes(page));
    }

    // Made up: these categories are in ProductStatusCap, but the whole page was not recorded.
    private static string? Category(Scenario scenario) =>
        scenario == Scenario.TrayEmpty ? "trayEmptyOrOpen" : scenario == Scenario.Jam ? "jamInPrinter" : scenario == Scenario.FeederMisfeed ? "scannerAdfMispick" : scenario == Scenario.Busy ? "processing" : null;

    private static string WithSleep(string page, int from, int to) => page.Replace(
        string.Create(CultureInfo.InvariantCulture, $">{from}minutes</dd:PowerSaveTimeout>"),
        string.Create(CultureInfo.InvariantCulture, $">{to}minutes</dd:PowerSaveTimeout>"), StringComparison.Ordinal);

    private static string WithKeySound(string page, string from, string to) =>
        page.Replace($">{from}</dd:KeyPressVolume>", $">{to}</dd:KeyPressVolume>", StringComparison.Ordinal);

    // The real one moved both at once, and left the country as it was.
    private static string WithLanguage(string page, string to) => page
        .Replace($">{UsualLanguage}</dd:DeviceLanguage>", $">{to}</dd:DeviceLanguage>", StringComparison.Ordinal)
        .Replace($">{UsualLanguage}</dd:PreferredLanguage>", $">{to}</dd:PreferredLanguage>", StringComparison.Ordinal);

    private static string WithCategory(string page, string category) => page.Insert(
        page.IndexOf("<psdyn:Status>", StringComparison.Ordinal),
        $"<psdyn:Status>\r\n\t\t<pscat:StatusCategory>{category}</pscat:StatusCategory>\r\n\t</psdyn:Status>\r\n\t");
}
