namespace PrinterApp.App.Ink;

/// <summary>What one print used, or several that no reading separates.</summary>
/// <param name="At">When it was over, or when the counters were first read after it if nobody saw its end.</param>
/// <param name="Pages">Counted by the printer, whoever printed them.</param>
/// <param name="IsMeasured">False when something else may have used ink around it, or when its cleanings were not seen to their end.</param>
/// <param name="Cartridges">Empty when it is not measured.</param>
/// <param name="IsEndKnown">Whether <paramref name="At"/> is its end.</param>
internal sealed record PrintInk(DateTimeOffset At, long Pages, bool IsMeasured, IReadOnlyList<PrintDrops> Cartridges, bool IsEndKnown = true);

/// <summary>Drops of one cartridge: those of two cartridges do not have the same size, and are never added.</summary>
/// <param name="Content">What went on the paper.</param>
/// <param name="Upkeep">What the printer used to look after its head around this print, a cleaning asked for by hand included.</param>
internal sealed record PrintDrops(IReadOnlyList<string> Colors, long Content, long Upkeep);
