using System.Xml.Linq;
using PrinterApp.Tests;

namespace PrinterApp.Repository.Tests;

public class ArchitectureTests
{
    // Only these may use Windows; the core must stay portable.
    private static readonly string[] WindowsProjects = ["src/WindowsShell/WindowsShell.csproj", "src/WindowsOcr/WindowsOcr.csproj"];

    [Fact]
    public void The_core_does_not_target_windows()
    {
        var offenders = Projects().Except(WindowsProjects)
            .Where(f => Load(f).Descendants("TargetFramework").Any(t => t.Value.Contains("windows", StringComparison.Ordinal)));
        Assert.Empty(offenders);
    }

    [Fact]
    public void The_core_does_not_depend_on_a_windows_project()
    {
        var offenders = Projects().Except(WindowsProjects)
            .Where(f => Load(f).Descendants("ProjectReference")
                .Any(r => WindowsProjects.Any(w => r.Attribute("Include")!.Value.EndsWith(Path.GetFileName(w), StringComparison.Ordinal))));
        Assert.Empty(offenders);
    }

    private static IEnumerable<string> Projects() =>
        SourceTree.Files().Where(f => f.StartsWith("src/", StringComparison.Ordinal) && f.EndsWith(".csproj", StringComparison.Ordinal));

    private static XDocument Load(string file) => XDocument.Load(Path.Combine(SourceTree.Root, file));
}
