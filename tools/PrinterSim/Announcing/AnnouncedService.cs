namespace PrinterApp.PrinterSim.Announcing;

/// <summary>A service a device offers on the network, in the terms of DNS-SD (RFC 6763).</summary>
/// <param name="Instance">Name shown to people, for example "Simulated printer".</param>
/// <param name="Type">Service type without its domain, for example "_ipp._tcp".</param>
/// <param name="Subtypes">Subtypes without their parent, for example "_universal".</param>
/// <param name="Text">Keys and values of the TXT record.</param>
public sealed record AnnouncedService(
    string Instance, string Type, IReadOnlyList<string> Subtypes, int Port, IReadOnlyDictionary<string, string> Text);
