using PrinterApp.App.Updates;
using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;
using PrinterApp.Updates;

namespace PrinterApp.App.Tests;

public sealed class UpdateSetupTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    [Theory]
    [InlineData(DataFolder.PortableMarker, "key", UpdateSource.Releases)]
    [InlineData(InstalledCopy.Uninstaller, "key", UpdateSource.Releases)]
    [InlineData(InstalledCopy.Uninstaller, "", UpdateSource.None)]
    [InlineData("other.txt", "key", UpdateSource.None)]
    public void Only_a_complete_copy_replaces_itself(string file, string key, UpdateSource expected)
    {
        File.WriteAllText(Path.Combine(_folder.Root, file), "");
        var product = new ProductInfo("Sample", "Sample", "0.1.0", "", "", key);
        Assert.Equal(expected, UpdateSetup.For(_folder.Root, isFromStore: false, product).Source);
    }

    public void Dispose() => _folder.Dispose();
}
