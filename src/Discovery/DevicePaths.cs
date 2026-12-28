namespace PrinterApp.Discovery;

/// <summary>
/// The paths under which a printer offers itself as a whole. On one port they all lead to the same
/// device. Any other path may be one queue among several, and only leads to the same device as itself.
/// </summary>
internal static class DevicePaths
{
    /// <summary>In the order in which they are worth trying.</summary>
    public static IReadOnlyList<string> Probed { get; } = ["ipp/print", "ipp", ""];

    private static readonly HashSet<string> WholeDevice = [.. Probed, "ipp/printer"];

    /// <summary>For two services of one kind, on the same port of the same host. An unknown path contradicts nothing.</summary>
    public static bool LeadToSameDevice(string? a, string? b) =>
        a is null || b is null || a == b || (WholeDevice.Contains(a) && WholeDevice.Contains(b));
}
