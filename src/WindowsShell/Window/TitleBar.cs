using System.Runtime.InteropServices;

namespace PrinterApp.WindowsShell.Window;

/// <summary>Paints the native title bar black. Windows keeps its buttons, snapping and shortcuts.</summary>
internal static partial class TitleBar
{
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    /// <remarks>Windows 10 does not know these attributes and keeps its dark title bar.</remarks>
    public static void Paint(IntPtr window, Color background, Color text)
    {
        Set(window, CaptionColor, ColorTranslator.ToWin32(background));
        Set(window, TextColor, ColorTranslator.ToWin32(text));
    }

    private static void Set(IntPtr window, int attribute, int value) =>
        _ = DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
