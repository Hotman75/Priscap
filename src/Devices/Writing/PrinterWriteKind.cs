namespace PrinterApp.Devices.Writing;

internal enum PrinterWriteKind
{
    /// <summary>To go on with a cartridge that is almost empty.</summary>
    ContinueWithCartridge,

    /// <summary>The delay before the printer goes to sleep.</summary>
    Sleep,

    /// <summary>How loud the keys of the printer are.</summary>
    KeySound,

    /// <summary>The language of the screen of the printer.</summary>
    ScreenLanguage,
}
