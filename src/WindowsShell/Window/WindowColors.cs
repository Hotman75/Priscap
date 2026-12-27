using Microsoft.Win32;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.WindowsShell.Window;

/// <summary>Colors painted before the interface is ready, so that the window never flashes.</summary>
internal static class WindowColors
{
    public static readonly Color Frame = Color.FromArgb(0x10, 0x12, 0x14);
    private static readonly Color Light = Color.FromArgb(0xE4, 0xE5, 0xE7);
    private static readonly Color Dark = Color.FromArgb(0x12, 0x13, 0x15);

    public static Color Background(ThemeChoice theme) => theme switch
    {
        ThemeChoice.Light => Light,
        ThemeChoice.Dark => Dark,
        _ => SystemPrefersLight() ? Light : Dark,
    };

    private static bool SystemPrefersLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is not 0;
}
