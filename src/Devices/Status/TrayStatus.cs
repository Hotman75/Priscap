namespace PrinterApp.Devices.Status;

public enum TrayState
{
    Unknown,

    /// <summary>Usable, with paper as far as the printer knows.</summary>
    Available,

    Empty,

    /// <summary>Not usable, without a clear cause: some printers say no more about an empty tray.</summary>
    Unavailable,
}

/// <summary>A paper tray.</summary>
/// <param name="Name">The one the printer gives, for example "InputTray1".</param>
/// <param name="Width">In micrometers, when known.</param>
/// <param name="Length">In micrometers, when known.</param>
/// <param name="Percent">How full it is, when the printer measures it.</param>
public sealed record TrayStatus(string Name, TrayState State, int? Width, int? Length, int? Percent)
{
    private const int LongestPhotoPaper = 180_000;

    /// <summary>Set for photo paper: 13 x 18 cm or smaller.</summary>
    public bool IsForPhotos => Width is { } width && Length is { } length && Math.Max(width, length) <= LongestPhotoPaper;
}
