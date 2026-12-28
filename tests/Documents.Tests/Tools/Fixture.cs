using PrinterApp.Documents.Tests.Making;
using PrinterApp.Tests;

namespace PrinterApp.Documents.Tests.Tools;

internal static class Fixture
{
    public static string Folder { get; } = Prepare();

    public static string PathOf(string name) => Path.Combine(Folder, name);

    public static byte[] Read(string name) => File.ReadAllBytes(PathOf(name));

    public static IOpenDocument Open(string name) => DocumentOpener.Open(PathOf(name), name == "password.pdf" ? FixtureSet.Password : null);

    public static IOpenDocument Open(byte[] content) => DocumentOpener.Open(new MemoryStream(content, writable: false));

    private static string Prepare()
    {
        var folder = Path.Combine(SourceTree.Root, "tests", "Fixtures", "documents");
        if (Environment.GetEnvironmentVariable(FixtureSet.UpdateVariable) == "1")
            foreach (var (name, make) in FixtureSet.Files) File.WriteAllBytes(Path.Combine(folder, name), make());
        return folder;
    }
}
