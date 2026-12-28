namespace PrinterApp.Scanning;

public enum ScanSource
{
    Glass,
    Feeder,
    FeederTwoSided,
}

internal static class ScanSources
{
    /// <summary>The name used in the capabilities.</summary>
    public static string CapabilityName(this ScanSource source) => source switch
    {
        ScanSource.Feeder => "feeder",
        ScanSource.FeederTwoSided => "feeder-two-sided",
        _ => "glass",
    };
}
