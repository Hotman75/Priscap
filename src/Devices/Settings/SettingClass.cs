namespace PrinterApp.Devices.Settings;

/// <summary>How much care a setting asks for.</summary>
public enum SettingClass
{
    /// <summary>A matter of taste, easy to undo.</summary>
    Comfort,

    /// <summary>It decides what the printer does by itself, or with its maker.</summary>
    Control,

    /// <summary>A mistake could lock the printer: the app never changes it, the printer's own page does.</summary>
    PageOnly,
}
