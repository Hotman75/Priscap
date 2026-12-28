namespace PrinterApp.Printing.Jobs;

/// <summary>What each registered value of "job-state-reasons" means for the user.</summary>
public static class JobReasonWords
{
    private static readonly Dictionary<string, JobCause> Causes = new(StringComparer.Ordinal)
    {
        ["waiting-for-user-action"] = JobCause.WaitsAtPrinter,
        ["job-password-wait"] = JobCause.WaitsAtPrinter,
        ["job-release-wait"] = JobCause.WaitsAtPrinter,
        ["job-digital-signature-wait"] = JobCause.WaitsAtPrinter,
        ["job-held-for-authorization"] = JobCause.WaitsAtPrinter,
        ["job-held-for-button-press"] = JobCause.WaitsAtPrinter,
        ["job-held-for-release"] = JobCause.WaitsAtPrinter,
        ["job-fetchable"] = JobCause.Held,
        ["job-held-for-review"] = JobCause.Held,
        ["job-hold-until-specified"] = JobCause.Held,
        ["job-delay-output-until-specified"] = JobCause.Held,
        ["job-suspended"] = JobCause.Held,
        ["job-suspending"] = JobCause.Held,
        ["job-suspended-by-operator"] = JobCause.Held,
        ["job-suspended-by-system"] = JobCause.Held,
        ["job-suspended-by-user"] = JobCause.Held,
        ["job-suspended-for-approval"] = JobCause.Held,
        ["printer-stopped"] = JobCause.PrinterStopped,
        ["printer-stopped-partly"] = JobCause.PrinterStopped,
        ["service-off-line"] = JobCause.PrinterStopped,
        ["job-queued"] = JobCause.WaitsForTurn,
        ["job-queued-for-marker"] = JobCause.WaitsForTurn,
        ["queued-in-device"] = JobCause.WaitsForTurn,
        ["resources-are-not-ready"] = JobCause.WaitsForTurn,

        ["account-authorization-failed"] = JobCause.AccountRefused,
        ["account-closed"] = JobCause.AccountRefused,
        ["account-info-needed"] = JobCause.AccountRefused,
        ["document-permission-error"] = JobCause.AccountRefused,
        ["document-security-error"] = JobCause.AccountRefused,
        ["digital-signature-did-not-verify"] = JobCause.AccountRefused,
        ["account-limit-reached"] = JobCause.LimitReached,
        ["compression-error"] = JobCause.DocumentUnreadable,
        ["document-access-error"] = JobCause.DocumentUnreadable,
        ["document-format-error"] = JobCause.DocumentUnreadable,
        ["document-password-error"] = JobCause.DocumentUnreadable,
        ["document-unprintable-error"] = JobCause.DocumentUnreadable,
        ["unsupported-document-format"] = JobCause.FormatRefused,
        ["unsupported-compression"] = JobCause.FormatRefused,
        ["digital-signature-type-not-supported"] = JobCause.FormatRefused,
        ["unsupported-attributes-or-values"] = JobCause.SettingsRefused,
        ["conflicting-attributes"] = JobCause.SettingsRefused,
        ["resources-are-not-supported"] = JobCause.SettingsRefused,
        ["job-canceled-at-device"] = JobCause.CanceledAtPrinter,
        ["job-canceled-by-operator"] = JobCause.CanceledAtPrinter,
        ["aborted-by-system"] = JobCause.StoppedByPrinter,
        ["submission-interrupted"] = JobCause.Interrupted,
        ["job-data-insufficient"] = JobCause.Interrupted,
        ["destination-uri-failed"] = JobCause.Interrupted,
        ["job-canceled-after-timeout"] = JobCause.TimedOut,
        ["errors-detected"] = JobCause.HadProblems,
        ["warnings-detected"] = JobCause.HadProblems,
        ["job-completed-with-errors"] = JobCause.HadProblems,
        ["job-completed-with-warnings"] = JobCause.HadProblems,
        ["job-printed-with-errors"] = JobCause.HadProblems,
        ["job-printed-with-warnings"] = JobCause.HadProblems,
        ["job-saved-with-errors"] = JobCause.HadProblems,
        ["job-saved-with-warnings"] = JobCause.HadProblems,
    };

    /// <summary>They tell the normal life of a job.</summary>
    private static readonly HashSet<string> Silent = new(StringComparer.Ordinal)
    {
        "", "none", "connected-to-destination", "connecting-to-destination", "job-canceled-by-user", "job-completed-successfully", "job-incoming",
        "job-interpreting", "job-outgoing", "job-printed-successfully", "job-printing", "job-restartable", "job-resuming", "job-saved-successfully",
        "job-saving", "job-spooling", "job-stored", "job-storing", "job-streaming", "job-transferring", "job-transforming", "processing-to-stop-point",
    };

    /// <summary>Those that say the least: anything else explains more.</summary>
    private static readonly JobCause[] LeastTelling = [JobCause.StoppedByPrinter, JobCause.WaitsForTurn, JobCause.HadProblems, JobCause.Other];

    /// <returns>Null when there is nothing to tell.</returns>
    public static JobCause? Meaning(string reason) =>
        Causes.TryGetValue(reason, out var cause) ? cause : Silent.Contains(reason) ? null : JobCause.Other;

    /// <summary>The one that explains the most.</summary>
    public static JobCause? Main(IEnumerable<string> reasons) =>
        reasons.Select(Meaning).Where(c => c is not null).OrderBy(c => Array.IndexOf(LeastTelling, c!.Value)).FirstOrDefault();
}
