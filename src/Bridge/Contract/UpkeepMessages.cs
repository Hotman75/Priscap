namespace PrinterApp.Bridge.Contract;

/// <summary>What the app remembers of the care of the print heads of a printer.</summary>
/// <param name="IsCleaning">The user went to start a cleaning on the printer, and has not said yet that it is over.</param>
/// <param name="RecentCleanings">Over the last 24 hours.</param>
/// <param name="ShouldWait">So many cleanings that another one now would mostly waste ink.</param>
/// <param name="RemindAt">When the user wants to be reminded to print a test page again, in milliseconds since 1970. Null without a reminder.</param>
public sealed record UpkeepState(bool IsCleaning, int RecentCleanings, bool ShouldWait, long? RemindAt);

/// <param name="Levels">Of the cartridges whose level was known before and after. Empty when the printer did not tell.</param>
public sealed record CleaningResult(IReadOnlyList<CleaningLevel> Levels, UpkeepState State);

/// <param name="Colors">In the form #RRGGBB.</param>
/// <param name="Before">In percent, as the printer says it, which is approximate. So is the other one.</param>
public sealed record CleaningLevel(string Name, IReadOnlyList<string> Colors, int Before, int After);

/// <param name="IsWanted">False forgets the reminder.</param>
public sealed record UpkeepReminder(string Id, bool IsWanted);

/// <param name="Name">Of the page, in the language of the user: the printer may show it.</param>
/// <param name="Letters">One capital letter for each of black, cyan, magenta and yellow, in the language of the user.</param>
/// <param name="IgnoresWarnings">The user has read them and wants to print all the same.</param>
public sealed record TestPageOrder(string Id, string Name, string Letters, bool IgnoresWarnings);
