namespace PrinterApp.Discovery;

/// <summary>
/// The ports where printers scan by habit. A printer may announce one and also answer on another,
/// without an identifier and under a generic model name.
/// </summary>
internal static class UsualPorts
{
    private static readonly HashSet<int> Escl = [80, 8080];

    public static bool LeadToSameDevice(DiscoveredService a, DiscoveredService b) =>
        a.Type == ServiceType.Escl && b.Type == ServiceType.Escl && Escl.Contains(a.Port) && Escl.Contains(b.Port)
        && DevicePaths.LeadToSameDevice(a.Path, b.Path);
}
