namespace PrinterApp.Bridge.Contract;

/// <summary>An ink printer that has not printed for long.</summary>
/// <param name="Days">At least that many.</param>
/// <param name="IsRead">The user was told.</param>
public sealed record PrinterPause(int Days, bool IsRead);

/// <param name="Cartridges">Empty when the printer does not say where its ink goes.</param>
/// <param name="Watch">Null when the printer does not say where its ink goes.</param>
public sealed record InkUse(IReadOnlyList<CartridgeUse> Cartridges, InkWatch? Watch);

/// <summary>What the counters of a printer, read around its prints and at rest, say of its cleanings.</summary>
/// <param name="Days">How long it has been watched.</param>
/// <param name="DaysLeft">Before the causes can be told; zero when they are.</param>
/// <param name="Pages">Printed meanwhile, by any computer.</param>
/// <param name="Causes">The heaviest first. Empty when nothing can be told yet, or when it did not clean itself.</param>
/// <param name="Tip">The one thing that would spare the most ink.</param>
/// <param name="ReminderDays">The user asked to be told after that many days without printing.</param>
public sealed record InkWatch(int Days, int DaysLeft, long Pages, IReadOnlyList<InkCauseShare> Causes, InkTip? Tip, int? ReminderDays);

/// <param name="Percent">Of the ink used by cleanings while the printer was watched.</param>
public sealed record InkCauseShare(InkCause Cause, int Percent);

/// <param name="Cause">What the user can change.</param>
/// <param name="Days">For <see cref="InkCause.PrintAfterRest"/>: the rest that costs, measured on this printer.</param>
public sealed record InkTip(InkCause Cause, int Percent, int? Days);

/// <param name="Days">Null to stop reminding.</param>
public sealed record PauseReminder(string Id, int? Days);

/// <param name="Colors">As #RRGGBB; empty when they are not known.</param>
/// <param name="UpkeepPercent">The share of the drops that went to cleaning, from the counters of the printer.</param>
public sealed record CartridgeUse(IReadOnlyList<string> Colors, int UpkeepPercent);
