using System.Globalization;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Scanning.Escl;

/// <summary>The status page of a scanner, with the end of its recent scans when it lists them.</summary>
internal sealed record EsclStatus(ScannerReading Scanner, IReadOnlyDictionary<string, string> JobStates)
{
    /// <summary>The age of each scan as written, for the scanners that tell it. Its unit depends on the scanner: see <see cref="ScanAge"/>.</summary>
    public IReadOnlyDictionary<string, int> JobAges { get; init; } = new Dictionary<string, int>();

    /// <returns>Null when this is not the status of a scanner.</returns>
    public static EsclStatus? Read(ReadOnlyMemory<byte> xml)
    {
        if (DeviceXml.Load(xml, "ScannerStatus") is not { } root) return null;
        var feeder = root.Child("AdfState")?.Value.Trim();
        var jobs = new Dictionary<string, string>();
        var ages = new Dictionary<string, int>();
        foreach (var job in root.Named("JobInfo"))
        {
            if (job.Child("JobUri")?.Value is not { } address || job.Child("JobState")?.Value.Trim() is not { } state) continue;
            jobs[JobId(address)] = state;
            if (int.TryParse(job.Child("Age")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var age)) ages[JobId(address)] = age;
        }
        return new(new(State(root.Child("State")?.Value.Trim()), Feeder(feeder), feeder), jobs) { JobAges = ages };
    }

    /// <summary>The last part of the address of a scan: some scanners give a path, others a complete address.</summary>
    public static string JobId(string address) => address.Trim().TrimEnd('/').Split('/')[^1];

    /// <summary>What prevents this scan from going on, or null.</summary>
    public ScanException? ProblemOf(string job, bool usesFeeder) => (usesFeeder ? FeederProblem() : null) ?? JobStates.GetValueOrDefault(job) switch
    {
        "Canceled" => new(ScanError.StoppedOnDevice),
        "Aborted" => new(ScanError.Failed) { Code = "Aborted" },
        _ => null,
    };

    /// <returns>Null when nothing is wrong with the feeder.</returns>
    public ScanException? FeederProblem() => Scanner.Feeder switch
    {
        FeederState.Jammed => Because(ScanError.FeederJam),
        FeederState.Misfed => Because(ScanError.FeederMisfeed),
        FeederState.Open => Because(ScanError.FeederOpen),
        _ => null,
    };

    public ScanException Because(ScanError error) => new(error) { Code = Scanner.FeederCode };

    private static ScannerState? State(string? word) => word switch
    {
        "Idle" => ScannerState.Idle,
        "Processing" or "Testing" => ScannerState.Busy,
        "Stopped" or "Down" => ScannerState.Stopped,
        _ => null,
    };

    private static FeederState Feeder(string? word) => word switch
    {
        "ScannerAdfEmpty" => FeederState.Empty,
        "ScannerAdfLoaded" or "ScannerAdfProcessing" => FeederState.Loaded,
        "ScannerAdfJam" => FeederState.Jammed,
        "ScannerAdfMispick" or "ScannerAdfMultipickDetected" or "ScannerAdfDuplexPageTooShort" or "ScannerAdfDuplexPageTooLong"
            or "ScannerAdfInputTrayFailed" or "ScannerAdfInputTrayOverloaded" => FeederState.Misfed,
        "ScannerAdfHatchOpen" => FeederState.Open,
        _ => FeederState.Unknown,
    };
}
