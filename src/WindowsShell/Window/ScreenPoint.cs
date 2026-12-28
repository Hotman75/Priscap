namespace PrinterApp.WindowsShell.Window;

/// <summary>A position on the screen, as mouse messages carry it.</summary>
internal static class ScreenPoint
{
    /// <remarks>Signed: a screen on the left of the main one has negative positions.</remarks>
    public static Point Of(nint value) => new((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
}
