using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Discovery;

namespace PrinterApp.App.Printers;

/// <summary>What a printer can do, in the few words a user looks for.</summary>
internal static class PrinterAbilities
{
    private static readonly string[] Margins =
        [CapabilityIds.PrintMarginLeft, CapabilityIds.PrintMarginRight, CapabilityIds.PrintMarginTop, CapabilityIds.PrintMarginBottom];

    public static bool CanPrint(IReadOnlyList<DiscoveredService> services) => services.Any(s => s.Type is ServiceType.Ipp or ServiceType.Ipps or ServiceType.RawPort);

    public static bool CanScan(IReadOnlyList<DiscoveredService> services) => services.Any(s => s.Type is ServiceType.Escl or ServiceType.EsclSecure);

    public static IReadOnlyList<PrinterAbility> Of(IReadOnlyList<DiscoveredService> services, CapabilitySet known)
    {
        bool Has(string id, Func<string, bool> value) => known[id]?.Values.Any(value) == true;
        (PrinterAbility Ability, bool IsPresent)[] all =
        [
            (PrinterAbility.Print, CanPrint(services)),
            (PrinterAbility.Color, Has(CapabilityIds.PrintColorModes, v => v == "color")),
            (PrinterAbility.TwoSided, Has(CapabilityIds.PrintSides, v => v.StartsWith("two-sided", StringComparison.Ordinal))),
            (PrinterAbility.Borderless, Margins.All(m => Has(m, v => v == "0"))),
            (PrinterAbility.Scan, CanScan(services)),
            (PrinterAbility.Feeder, Has(CapabilityIds.ScanSources, v => v.StartsWith("feeder", StringComparison.Ordinal))),
            (PrinterAbility.FeederTwoSided, Has(CapabilityIds.ScanSources, v => v == "feeder-two-sided")),
            (PrinterAbility.Identify, Has(CapabilityIds.IdentifyActions, _ => true)),
        ];
        return [.. all.Where(a => a.IsPresent).Select(a => a.Ability)];
    }
}
