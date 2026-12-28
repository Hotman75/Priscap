namespace PrinterApp.Devices.Status;

/// <summary>The numbers of the standard printer tables (RFC 3805), which IPP repeats.</summary>
internal static class StandardLevels
{
    private const int TenThousandthsOfInch = 3, Micrometers = 4, PercentUnit = 19;

    /// <summary>Negative levels are not quantities: -1 no limit, -2 unknown, -3 at least one left.</summary>
    /// <param name="unit">The level is already a percentage with some of them, even without a capacity.</param>
    public static int? Percent(int? level, int? capacity, int? unit = null) => (level, capacity) switch
    {
        ( >= 0, > 0) => (int)Math.Clamp(Math.Round(100.0 * level.Value / capacity.Value), level.Value > 0 ? 1 : 0, 100),
        ( >= 0 and <= 100, _) when unit == PercentUnit => level,
        _ => null,
    };

    /// <summary>The tables give the room left in a waste container; the app shows how full it is.</summary>
    public static int? Filled(int? roomLeft) => 100 - roomLeft;

    public static int? ToMicrometers(int? size, int? unit) => (size, unit) switch
    {
        ( > 0, Micrometers) => size,
        ( > 0 and < 1_000_000, TenThousandthsOfInch) => (int)Math.Round(size.Value * 2.54),
        _ => null,
    };

    /// <param name="status">Three bits for the availability, then flags for the alerts and for "off-line".</param>
    public static TrayState TrayState(int? status, int? level)
    {
        const int critical = 16, offline = 32;
        if (level == 0) return Status.TrayState.Empty;
        if (status is not >= 0) return level is > 0 or -3 ? Status.TrayState.Available : Status.TrayState.Unknown;
        // Odd numbers: 1 on request, 3 broken, 5 unknown.
        if ((status & (critical | offline)) != 0 || (status & 7) is 1 or 3) return Status.TrayState.Unavailable;
        return (status & 7) == 5 ? Status.TrayState.Unknown : Status.TrayState.Available;
    }
}
