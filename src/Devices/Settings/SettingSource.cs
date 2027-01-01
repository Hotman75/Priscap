namespace PrinterApp.Devices.Settings;

/// <summary>Where the value was read, which is how far it can be trusted.</summary>
public enum SettingSource
{
    /// <summary>In the standard that printers of any maker follow.</summary>
    Standard,

    /// <summary>In a page that only this maker has.</summary>
    Maker,
}
