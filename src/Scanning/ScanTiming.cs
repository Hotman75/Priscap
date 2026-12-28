namespace PrinterApp.Scanning;

public sealed record ScanTiming
{
    public TimeSpan Connect { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>For the state of the scanner.</summary>
    public TimeSpan Answer { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>For the start of a scan: some scanners warm up before they answer. Given up too early, the scan would run for nobody.</summary>
    public TimeSpan Start { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long a scanner busy with something else is asked again to start.</summary>
    public TimeSpan WhileBusy { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long a page may take to be read. A colored page of 1200 dots per inch takes minutes, and many scanners say nothing meanwhile.
    /// </summary>
    public TimeSpan Page { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>How long a page may stop arriving once it has started.</summary>
    public TimeSpan Stall { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long a scanner may be out of reach, during a scan, before it is given up.</summary>
    public TimeSpan OutOfReach { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>How long a page already read may still arrive once the scanner reports a problem, or its sheets may take to be counted.</summary>
    public TimeSpan Grace { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>How often the scanner is checked while a page is awaited.</summary>
    public TimeSpan BetweenChecks { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The longest wait before asking again, whatever the scanner says.</summary>
    public TimeSpan LongestRetry { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>How long to wait between two readings of the age of a scan, to learn its unit.</summary>
    public TimeSpan BetweenAges { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>How long to try to stop the scanner.</summary>
    public TimeSpan Stop { get; init; } = TimeSpan.FromSeconds(8);
}
