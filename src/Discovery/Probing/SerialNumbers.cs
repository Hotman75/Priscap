namespace PrinterApp.Discovery.Probing;

/// <summary>Finds the serial number in what a printer says over IPP.</summary>
internal static class SerialNumbers
{
    private const int MinimumLength = 5, MaximumLength = 64;

    private static readonly string[] Keys = ["SN", "SERN", "SERIALNUMBER"];

    /// <summary>What makers leave when they fill in nothing.</summary>
    private static readonly string[] Placeholders = ["unknown", "notavailable", "notspecified", "defaultstring", "serialnumber", "tobefilledbyoem", "undefined"];

    /// <param name="deviceId">IEEE 1284 form: "MFG:...;MDL:...;SN:...;".</param>
    public static string? Read(string? attribute, string? deviceId) =>
        Plausible(attribute) ?? Plausible(deviceId?.Split(';')
            .Select(field => field.Split(':', 2))
            .FirstOrDefault(pair => pair.Length == 2 && Keys.Contains(pair[0].Trim(), StringComparer.OrdinalIgnoreCase))?[1]);

    /// <summary>Some printers give "12", "00000000" or "123456789", the same for all: that would mix them up.</summary>
    private static string? Plausible(string? text)
    {
        text = text?.Trim();
        return text is { Length: >= MinimumLength and <= MaximumLength } && text.Distinct().Skip(1).Any() && !IsSequence(text)
            && !Placeholders.Contains(string.Concat(text.Where(char.IsLetterOrDigit)), StringComparer.OrdinalIgnoreCase) ? text : null;
    }

    private static bool IsSequence(string text) => "01234567890".Contains(text, StringComparison.Ordinal) || "9876543210".Contains(text, StringComparison.Ordinal);
}
