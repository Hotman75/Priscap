namespace PrinterApp.Devices.Writing;

internal enum PrinterWriteKind
{
    /// <summary>To go on with a cartridge that is almost empty.</summary>
    ContinueWithCartridge,

    /// <summary>The delay before the printer goes to sleep.</summary>
    Sleep,
}
