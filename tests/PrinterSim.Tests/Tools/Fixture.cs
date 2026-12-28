using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>The recordings, read from the repository and not from the simulator.</summary>
internal static class Fixture
{
    public static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests", "Fixtures", "hp-officejet-5740", name));
}
