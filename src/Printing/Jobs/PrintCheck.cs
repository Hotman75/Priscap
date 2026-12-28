using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Jobs;

/// <summary>What the printer answers to a print it is only asked to examine.</summary>
/// <param name="WasExamined">False when the printer cannot do it: nothing is known then.</param>
/// <param name="Ignored">The settings it would leave aside or replace.</param>
public sealed record PrintCheck(bool WasExamined, IReadOnlyList<PrintSetting> Ignored);
