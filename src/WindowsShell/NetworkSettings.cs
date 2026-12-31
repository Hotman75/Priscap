using System.Diagnostics;

namespace PrinterApp.WindowsShell;

/// <summary>The page of the Windows settings where a network is called private or public.</summary>
internal static class NetworkSettings
{
    public static void Open()
    {
        using var _ = Process.Start(new ProcessStartInfo("ms-settings:network-status") { UseShellExecute = true });
    }
}
