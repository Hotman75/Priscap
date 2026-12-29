namespace PrinterApp.Bridge.Contract;

/// <summary>An ink printer that has not printed for long.</summary>
/// <param name="Days">At least that many.</param>
/// <param name="IsRead">The user was told.</param>
public sealed record PrinterPause(int Days, bool IsRead);

/// <param name="Cartridges">Empty when the printer does not say where its ink goes.</param>
/// <param name="Watch">Null when the printer does not say where its ink goes.</param>
/// <param name="Estimate">When it does not, but gives its levels and counts its pages.</param>
public sealed record InkUse(IReadOnlyList<CartridgeUse> Cartridges, InkWatch? Watch, InkEstimate? Estimate = null);

/// <summary>What the levels of any printer say of its cleanings: how much they fell while no page was printed.</summary>
/// <param name="DaysLeft">Before it can be told; zero when it can.</param>
/// <param name="Cartridges">Empty as long as the levels did not fall enough.</param>
public sealed record InkEstimate(int DaysLeft, IReadOnlyList<CartridgeUse> Cartridges);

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
/// <param name="UpkeepPercent">The share of the ink that went to cleaning: of the drops counted by the printer, or of the fall of the level in an estimate.</param>
public sealed record CartridgeUse(IReadOnlyList<string> Colors, int UpkeepPercent);

/// <summary>Where the ink of the last prints went.</summary>
/// <param name="CountsInk">False when no count of the ink of this printer was ever read.</param>
/// <param name="IsMeasuring">A print goes on, or the printer may still be looking after its head.</param>
/// <param name="Unmeasured">Among the last prints, those of which nothing sure can be told.</param>
/// <param name="Prints">The latest first.</param>
public sealed record InkOfPrints(bool CountsInk, bool IsMeasuring, int Unmeasured, IReadOnlyList<MeasuredPrint> Prints);

/// <param name="At">When it was over, in milliseconds since 1970 (UTC).</param>
/// <param name="Pages">As counted by the printer.</param>
/// <param name="Cartridges">Those that were used.</param>
public sealed record MeasuredPrint(long At, long Pages, IReadOnlyList<PrintedShare> Cartridges);

/// <param name="Colors">As #RRGGBB; empty when they are not known.</param>
/// <param name="PagePercent">The share of the ink that went on the pages. The rest looked after the head.</param>
public sealed record PrintedShare(IReadOnlyList<string> Colors, int PagePercent);
