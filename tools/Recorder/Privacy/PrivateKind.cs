namespace PrinterApp.Recorder.Privacy;

internal enum PrivateKind
{
    Serial,
    Uuid,
    Mac,

    /// <summary>The last six digits of a MAC address, which printers put in their names.</summary>
    MacEnd,
    NetworkName,

    /// <summary>A machine, in an address or on the local network.</summary>
    Host,

    /// <summary>Raw state and counters of an IEEE 1284 identifier.</summary>
    State,

    /// <summary>Cartridges, accounts, firmware download.</summary>
    Identifier,

    /// <summary>What a person has typed: place, contact, name of the printer.</summary>
    Text,
}
