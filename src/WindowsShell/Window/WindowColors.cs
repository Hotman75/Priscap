namespace PrinterApp.WindowsShell.Window;

/// <summary>Colors painted before the interface is ready, so that the window never flashes.</summary>
internal static class WindowColors
{
    /// <summary>The black shell around the interface, the same in both themes (see tokens.css).</summary>
    public static readonly Color Shell = Color.FromArgb(0x10, 0x12, 0x14);
    public static readonly Color ShellHover = Color.FromArgb(0x2A, 0x2C, 0x2E);
}
