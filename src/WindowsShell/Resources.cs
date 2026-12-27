using System.Reflection;

namespace PrinterApp.WindowsShell;

/// <summary>The files embedded in the program.</summary>
internal static class Resources
{
    public static Stream? Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
}
