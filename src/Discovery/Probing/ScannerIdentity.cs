namespace PrinterApp.Discovery.Probing;

/// <summary>Who a scanner says it is, in its eSCL capabilities.</summary>
internal sealed record ScannerIdentity(string? Model, Guid? Uuid)
{
    /// <summary>Leaves out the UUID, which is private.</summary>
    public override string ToString() => $"{nameof(ScannerIdentity)} {Model}";

    /// <returns>Null when this is not the description of a scanner.</returns>
    public static ScannerIdentity? Read(ReadOnlyMemory<byte> xml)
    {
        if (DeviceXml.Load(xml, "ScannerCapabilities") is not { } root) return null;
        string? Text(string name) => root.Child(name)?.Value.Trim() is { Length: > 0 } text ? text : null;
        return new(Text("MakeAndModel"), DeviceUuid.Parse(Text("UUID")));
    }
}
