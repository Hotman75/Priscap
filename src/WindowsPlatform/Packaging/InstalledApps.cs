using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace PrinterApp.WindowsPlatform.Packaging;

/// <summary>The list of installed apps that the settings of Windows show for this user.</summary>
[SupportedOSPlatform("windows")]
public static class InstalledApps
{
    public const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>An installed copy that replaced itself has another version than the one its installer wrote.</summary>
    /// <param name="id">The name that the installer gives to the app.</param>
    /// <param name="folder">Where this copy is: another one is left alone.</param>
    public static void NoteVersion(string id, string folder, string version, string root = Key)
    {
        try
        {
            using var app = Registry.CurrentUser.OpenSubKey($@"{root}\{id}_is1", writable: true);
            if (app?.GetValue("InstallLocation") is not string installed || !AreSame(installed, folder)) return;
            if (app.GetValue("DisplayVersion") as string != version) app.SetValue("DisplayVersion", version);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            // Only the number shown in Windows is late.
        }
    }

    private static bool AreSame(string one, string other) =>
        string.Equals(Path.TrimEndingDirectorySeparator(one), Path.TrimEndingDirectorySeparator(other), StringComparison.OrdinalIgnoreCase);
}
