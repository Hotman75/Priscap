using System.Runtime.Versioning;
using Microsoft.Win32;
using PrinterApp.WindowsPlatform.Packaging;

namespace PrinterApp.WindowsPlatform.Tests;

[SupportedOSPlatform("windows")]
public sealed class InstalledAppsTests : IDisposable
{
    // Never the real list.
    private readonly string _root = $@"Software\PrinterAppTests-{Guid.NewGuid():N}";

    public InstalledAppsTests()
    {
        using var app = Registry.CurrentUser.CreateSubKey($@"{_root}\Sample_is1");
        app.SetValue("InstallLocation", @"C:\Apps\Sample\");
        app.SetValue("DisplayVersion", "0.1.0");
    }

    private string? Version
    {
        get
        {
            using var app = Registry.CurrentUser.OpenSubKey($@"{_root}\Sample_is1");
            return app?.GetValue("DisplayVersion") as string;
        }
    }

    [Theory]
    [InlineData("Sample", @"c:\apps\sample", "0.2.0")]
    [InlineData("Sample", @"C:\Elsewhere", "0.1.0")]
    [InlineData("Other", @"C:\Apps\Sample", "0.1.0")]
    public void Only_the_copy_that_was_installed_there_changes_its_version(string id, string folder, string expected)
    {
        InstalledApps.NoteVersion(id, folder, "0.2.0", _root);
        Assert.Equal(expected, Version);
    }

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_root);
}
