using PrinterApp.Devices.Status;

namespace PrinterApp.Devices.Hp;

/// <summary>
/// Explains a stop that the standard words leave unclear, with the word an HP printer gives to its own state.
/// Only what was recorded on a real printer is believed.
/// </summary>
internal static class HpStop
{
    /// <summary>Stopped until somebody confirms on its screen that it may go on with this cartridge.</summary>
    private const string InkToConfirm = "cartridgeVeryLow";

    /// <summary>They stop nothing. Next to any other word, the reason stays unclear.</summary>
    private static readonly string[] Harmless = ["genuineHP", "inPowerSave", "ready"];

    /// <summary>It stopped, and nothing it said tells why.</summary>
    public static bool IsUnclear(PrinterStatus status) =>
        status.State == PrinterState.Stopped && status.Conditions.All(c => c.Severity != ConditionSeverity.Blocking || c.Kind == ConditionKind.Other);

    /// <returns>The same status when the words explain nothing.</returns>
    public static PrinterStatus Explain(PrinterStatus status, IReadOnlyList<string> words)
    {
        if (!IsUnclear(status) || !words.Contains(InkToConfirm) || words.Any(w => w != InkToConfirm && !Harmless.Contains(w))) return status;
        var cause = ConditionReader.Locate(new(ConditionKind.SupplyToConfirm, ConditionSeverity.Blocking, InkToConfirm), status.Trays, status.Supplies);
        // "Almost empty, you can keep printing" would say the opposite of the same cartridge.
        return status with
        {
            Conditions = [cause, .. status.Conditions.Where(c => c.Kind != ConditionKind.SupplyLow && c.Severity != ConditionSeverity.Blocking)],
        };
    }
}
