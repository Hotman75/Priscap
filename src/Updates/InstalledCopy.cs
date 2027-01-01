namespace PrinterApp.Updates;

/// <summary>A copy that the installer put in place, as opposed to one that was unzipped.</summary>
public static class InstalledCopy
{
    /// <summary>What the installer leaves next to the program, to remove it later.</summary>
    public const string Uninstaller = "unins000.exe";

    public static bool IsIn(string folder) => File.Exists(Path.Combine(folder, Uninstaller));
}
