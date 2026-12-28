namespace PrinterApp.PrinterSim.Printing;

/// <summary>What Identify-Printer asked for, such as "flash" or "sound".</summary>
public sealed record IdentifyRequest(IReadOnlyList<string> Actions, string? Message);
