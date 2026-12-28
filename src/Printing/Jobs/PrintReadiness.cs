using PrinterApp.Devices.Status;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Jobs;

/// <summary>What stands in the way of a print, before it is sent. The user may always go on: printers are sometimes wrong.</summary>
/// <param name="IsReachable">False when the printer does not answer.</param>
/// <param name="AcceptsJobs">False only when the printer says so.</param>
/// <param name="Obstacles">What has to be solved, the most serious first.</param>
public sealed record PrintReadiness(bool IsReachable, bool AcceptsJobs, IReadOnlyList<Condition> Obstacles)
{
    private const int MicrometersPerUnit = 10;

    public bool IsReady => IsReachable && AcceptsJobs && Obstacles.Count == 0;

    public static PrintReadiness Of(PrinterStatus status, PaperChoice paper)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(paper);
        var lacksPaper = LacksPaper(status.Trays, paper);
        var obstacles = status.Conditions.Where(c => c.Severity == ConditionSeverity.Blocking || (lacksPaper && c.Kind == ConditionKind.PaperEmpty)).ToList();
        // A printer that waits quietly may only complain once the job is there.
        if (lacksPaper && !obstacles.Any(c => c.Kind == ConditionKind.PaperEmpty))
            obstacles.Add(new(ConditionKind.PaperEmpty, ConditionSeverity.Attention, "") { IsCertain = false });
        return new(status.State != PrinterState.Unreachable, status.AcceptsJobs != false, obstacles);
    }

    /// <summary>The trays are looked at one by one: an empty photo tray does not prevent an ordinary page.</summary>
    private static bool LacksPaper(IReadOnlyList<TrayStatus> trays, PaperChoice paper)
    {
        if (Chosen(trays, paper.Tray) is { } chosen) return chosen.State == TrayState.Empty;
        var usable = trays.Where(t => !t.IsForPhotos || Fits(t, paper)).ToList();
        return usable.Count > 0 && usable.All(t => t.State == TrayState.Empty);
    }

    /// <summary>The trays of the settings and those of the status rarely have the same names. Null when in doubt.</summary>
    private static TrayStatus? Chosen(IReadOnlyList<TrayStatus> trays, string? keyword)
    {
        if (keyword is null) return null;
        var found = trays.Where(t => Letters(t.Name) == Letters(keyword)).ToList();
        if (found.Count == 0) found = keyword switch
        {
            "main" => [.. trays.Where(t => !t.IsForPhotos)],
            "photo" => [.. trays.Where(t => t.IsForPhotos)],
            _ => [],
        };
        return found is [var only] ? only : null;
    }

    private static string Letters(string name) => string.Concat(name.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();

    private static bool Fits(TrayStatus tray, PaperChoice paper) =>
        Math.Max(paper.Width, paper.Height) * MicrometersPerUnit <= Math.Max(tray.Width ?? 0, tray.Length ?? 0) + 1000;
}
