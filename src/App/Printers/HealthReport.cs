using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Status;

namespace PrinterApp.App.Printers;

/// <summary>Turns a status into what the interface shows. The names of the two lists of values are the same.</summary>
internal static class HealthReport
{
    public static PrinterHealth Checking { get; } = new(HealthState.Checking, [], [], []);

    public static PrinterHealth Unreachable { get; } = new(HealthState.Unreachable, [], [], []);

    public static PrinterHealth Of(PrinterStatus status) => new(
        Same<HealthState>(status.State),
        Causes(status),
        [.. status.Trays.Select(t => new PaperTray(t.Name, Same<PaperTrayState>(t.State), t.IsForPhotos))],
        [.. status.Supplies.Select(s => new PrinterSupply(s.Name, Same<PrinterSupplyKind>(s.Kind), s.Colors, s.Percent, Same<PrinterSupplyState>(s.State)))],
        status.AcceptsJobs ?? true);

    private static List<HealthCause> Causes(PrinterStatus status)
    {
        List<HealthCause> causes =
        [
            .. status.Conditions.OrderByDescending(c => c.Severity).ThenByDescending(c => c.IsCertain).Select(c =>
                new HealthCause(Same<HealthCauseKind>(c.Kind), Same<HealthSeverity>(c.Severity), c.IsCertain, c.Subjects, c.CanContinue)),
        ];
        if (status.IsUnexplained) causes[0] = causes[0] with { Message = status.Message };
        return causes;
    }

    public static T Same<T>(Enum value) where T : struct, Enum => Enum.Parse<T>(value.ToString());
}
