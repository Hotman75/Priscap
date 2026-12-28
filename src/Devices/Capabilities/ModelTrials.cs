namespace PrinterApp.Devices.Capabilities;

/// <summary>What was measured with real pages on some models, and that no printer announces.</summary>
public static class ModelTrials
{
    private static readonly (string Model, string[] Ids, DateTimeOffset SeenAt)[] Known =
    [
        // Ink levels read before and after each page.
        ("HP Officejet 5740", [CapabilityIds.PrintBlackInkOnly, CapabilityIds.PrintColorInksOnly], new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero)),
    ];

    /// <summary>Adds the trials of the model. Those made on the printer itself still win.</summary>
    /// <param name="model">As the printer gives it, for example "HP Officejet 5740 series [ABC123]".</param>
    public static CapabilitySet Complete(CapabilitySet printer, string? model)
    {
        ArgumentNullException.ThrowIfNull(printer);
        var trials = Known.Where(k => IsModel(model, k.Model))
            .SelectMany(k => k.Ids.Select(id => new Capability(id, ["yes"], CapabilitySource.Community, CapabilityEvidence.Reported, k.SeenAt))).ToList();
        return trials.Count == 0 ? printer : new([.. printer.All, .. trials]);
    }

    /// <summary>"HP Officejet 5740" is not "HP Officejet 57400".</summary>
    private static bool IsModel(string? told, string known) =>
        told is not null && told.StartsWith(known, StringComparison.OrdinalIgnoreCase) && (told.Length == known.Length || !char.IsLetterOrDigit(told[known.Length]));
}
