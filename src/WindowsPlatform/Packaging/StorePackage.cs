using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PrinterApp.WindowsPlatform.Packaging;

/// <summary>Tells whether Windows installed the app as a package, as the Store does.</summary>
[SupportedOSPlatform("windows")]
public static partial class StorePackage
{
    private const int NoPackage = 15700;

    public static bool IsCurrent
    {
        get
        {
            uint length = 0;
            return GetCurrentPackageFullName(ref length, 0) != NoPackage;
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetCurrentPackageFullName(ref uint length, nint name);
}
