namespace PrinterApp.Discovery;

internal static class DeviceUuid
{
    private const string Prefix = "urn:uuid:";

    /// <summary>Reads the forms seen on printers, with or without "urn:uuid:". All zeros identify nothing.</summary>
    public static Guid? Parse(string? text)
    {
        if (text is null) return null;
        text = text.Trim();
        if (text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) text = text[Prefix.Length..];
        return Guid.TryParse(text, out var uuid) && uuid != Guid.Empty ? uuid : null;
    }
}
