using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.Storage.Tests;

public sealed class DataFolderTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Files_go_to_the_user_folder_by_default() =>
        Assert.Equal(_folder[@"user\app"], Locate(null).Root);

    [Fact]
    public void Files_stay_next_to_the_program_with_the_marker()
    {
        Directory.CreateDirectory(_folder["program"]);
        File.WriteAllText(Path.Combine(_folder["program"], DataFolder.PortableMarker), "");
        Assert.Equal(_folder[@"program\data"], Locate(null).Root);
    }

    [Fact]
    public void The_command_line_wins() => Assert.Equal(_folder["chosen"], Locate(_folder["chosen"]).Root);

    private DataFolder Locate(string? chosen) => DataFolder.Locate(chosen, _folder["program"], _folder["user"], "app");
}
