using System.Text;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>What makes one scanner different from another. The two models take opposite sides wherever the standard leaves a choice.</summary>
internal sealed record ScannerModel(string Version, ReadOnlyMemory<byte> Capabilities)
{
    public required TimeSpan PageTime { get; init; }

    public int FeederPages { get; init; }

    /// <summary>The address of a new scan is complete, or only a path.</summary>
    public bool GivesAbsoluteLocation { get; init; }

    /// <summary>A page that is not ready makes the client wait, or is answered by "503, try again".</summary>
    public bool WaitsUntilReady { get; init; }

    public required Func<Scenario, (string Scanner, string Feeder)> State { get; init; }

    /// <summary>The recorded status, given as it is when it applies.</summary>
    public Func<Scenario, ReadOnlyMemory<byte>?> RecordedStatus { get; init; } = _ => null;

    /// <summary>Glass, and an empty feeder as when it was recorded.</summary>
    public static ScannerModel HpOfficejet5740()
    {
        var status = Recordings.Read("hp/escl/ScannerStatus.xml");
        return new("2.5", Recordings.Read("hp/escl/ScannerCapabilities.xml"))
        {
            PageTime = TimeSpan.FromSeconds(0.4),
            GivesAbsoluteLocation = true,
            WaitsUntilReady = true,
            State = s => (s == Scenario.Busy ? "Processing" : "Idle", s == Scenario.FeederMisfeed ? "ScannerAdfLoaded" : "ScannerAdfEmpty"),
            // Seen on the real one: it says that the feeder is loaded even when it cannot catch the sheets.
            // The faults of the printing side do not change the scanner.
            RecordedStatus = s => s == Scenario.Busy || s == Scenario.FeederMisfeed ? default(ReadOnlyMemory<byte>?) : status,
        };
    }

    /// <summary>The generic scanner as a part of the generic printer: one device gives one UUID.</summary>
    public static ScannerModel OfGenericPrinter()
    {
        var alone = Generic();
        var text = Encoding.UTF8.GetString(alone.Capabilities.Span);
        return alone with { Capabilities = Encoding.UTF8.GetBytes(text.Replace("0000000000a3</scan:UUID>", "0000000000a1</scan:UUID>", StringComparison.Ordinal)) };
    }

    public static ScannerModel Generic() => new("2.63", Recordings.Read("generic/generic-scanner.xml"))
    {
        PageTime = TimeSpan.FromSeconds(0.3),
        FeederPages = 3,
        State = s => s switch
        {
            _ when s == Scenario.TrayEmpty => ("Idle", "ScannerAdfEmpty"),
            _ when s == Scenario.Jam => ("Stopped", "ScannerAdfJam"),
            _ when s == Scenario.Busy => ("Processing", "ScannerAdfLoaded"),
            _ => ("Idle", "ScannerAdfLoaded"),
        },
    };
}
