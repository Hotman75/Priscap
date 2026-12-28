namespace PrinterApp.Devices.Status;

/// <summary>Turns the reasons given by a printer into conditions, without believing them blindly.</summary>
internal static class ConditionReader
{
    private const string Report = "-report", Warning = "-warning", Error = "-error";

    /// <summary>Not a word of the printer: it stopped without saying why.</summary>
    private const string Unexplained = "stopped";

    public static bool IsUnexplained(Condition condition) => condition is { Kind: ConditionKind.Other, Reason: Unexplained };

    /// <param name="reasons">In the words of IPP, for example "media-empty-error".</param>
    public static IReadOnlyList<Condition> Read(
        PrinterState state, IEnumerable<string> reasons, IReadOnlyList<TrayStatus> trays, IReadOnlyList<Supply> supplies)
    {
        var isStopped = state == PrinterState.Stopped;
        var found = reasons.Select(DeviceWords.Keyword).Where(r => r is not ("none" or "")).Take(64)
            .Select(r => Parse(r, isStopped)).OfType<Condition>()
            .Select(c => Locate(c, trays, supplies)).ToList();
        // Stopped for a reason it does not give: say that the cause is unknown rather than accuse something else.
        if (isStopped && !found.Any(c => c.Severity == ConditionSeverity.Blocking))
            found.Add(new(ConditionKind.Other, ConditionSeverity.Blocking, Unexplained) { IsCertain = false });
        return [.. found.GroupBy(c => (c.Kind, c.Kind == ConditionKind.Other ? c.Reason : null)).Select(g => g.MaxBy(c => c.Severity)!)
            .OrderByDescending(c => c.Severity).ThenBy(c => Rank(c.Kind)).ThenByDescending(c => c.IsCertain)];
    }

    /// <summary>An open door or a jam often makes a printer say that it has no paper: the true cause comes first.</summary>
    private static int Rank(ConditionKind kind) => kind switch
    {
        ConditionKind.CoverOpen or ConditionKind.PaperJam or ConditionKind.Offline => 0,
        ConditionKind.PaperEmpty => 2,
        ConditionKind.Other => 3,
        _ => 1,
    };

    /// <returns>Null when the reason tells nothing to the user.</returns>
    private static Condition? Parse(string reason, bool isStopped)
    {
        var (word, severity) = reason switch
        {
            _ when reason.EndsWith(Report, StringComparison.Ordinal) => (reason[..^Report.Length], ConditionSeverity.Information),
            _ when reason.EndsWith(Warning, StringComparison.Ordinal) => (reason[..^Warning.Length], ConditionSeverity.Attention),
            _ when reason.EndsWith(Error, StringComparison.Ordinal) => (reason[..^Error.Length], isStopped ? ConditionSeverity.Blocking : ConditionSeverity.Attention),
            _ => (reason, isStopped ? ConditionSeverity.Blocking : ConditionSeverity.Information),
        };
        if (severity == ConditionSeverity.Blocking && ReasonWords.IsForecast(word)) severity = ConditionSeverity.Attention;
        return ReasonWords.Meaning(word) is { } kind ? new(kind, severity, reason) { IsCertain = kind != ConditionKind.Other } : null;
    }

    /// <summary>Finds the trays or the supplies a condition speaks of.</summary>
    public static Condition Locate(Condition condition, IReadOnlyList<TrayStatus> trays, IReadOnlyList<Supply> supplies) => condition.Kind switch
    {
        ConditionKind.PaperEmpty => LocatePaper(condition, trays),
        ConditionKind.SupplyEmpty => condition with { Subjects = Places(supplies, s => s is { Kind: not SupplyKind.Waste, State: SupplyState.Empty }) },
        ConditionKind.SupplyLow => condition with { Subjects = Places(supplies, s => s is { Kind: not SupplyKind.Waste, State: SupplyState.Low or SupplyState.Empty }) },
        ConditionKind.WasteFull or ConditionKind.WasteAlmostFull => condition with { Subjects = Places(supplies, s => s.Kind == SupplyKind.Waste) },
        _ => condition,
    };

    /// <summary>"No paper" often speaks of a tray nobody uses. It only stops the printer when it says so itself.</summary>
    private static Condition LocatePaper(Condition condition, IReadOnlyList<TrayStatus> trays)
    {
        var empty = Places(trays, t => t.State is TrayState.Empty);
        if (empty.Count == 0) empty = Places(trays, t => t.State is TrayState.Unavailable);
        // Photo paper does not replace the ordinary paper that is missing.
        var isOrdinaryPaperMissing = empty.Any(i => !trays[i].IsForPhotos);
        var hasPaperElsewhere = trays.Any(t => t.State == TrayState.Available && !(isOrdinaryPaperMissing && t.IsForPhotos));
        return condition with
        {
            Subjects = empty,
            Severity = hasPaperElsewhere && condition.Severity != ConditionSeverity.Blocking ? ConditionSeverity.Information : condition.Severity,
            IsCertain = !(hasPaperElsewhere && condition.Severity == ConditionSeverity.Blocking),
        };
    }

    private static IReadOnlyList<int> Places<T>(IReadOnlyList<T> items, Func<T, bool> isConcerned) =>
        [.. Enumerable.Range(0, items.Count).Where(i => isConcerned(items[i]))];
}
