using PrinterApp.Tests;
using PrinterApp.Updates.Tests.Tools;

namespace PrinterApp.Updates.Tests;

public sealed class ProgramFilesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly string _program, _package;
    private readonly ProgramFiles _files;

    public ProgramFilesTests()
    {
        _program = Directory.CreateDirectory(Path.Combine(_folder.Root, "program")).FullName;
        _package = Path.Combine(_folder.Root, "package.zip");
        _files = new(_program);
        Write("Sample.exe", "old program");
        Write("LICENSE.txt", "old license");
        Write("mine.txt", "mine");
    }

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_program, name), text);

    private string Read(string name) => File.ReadAllText(Path.Combine(_program, name));

    private int Count => Directory.GetFiles(_program).Length;

    private void Prepare(params (string, string)[] files)
    {
        File.WriteAllBytes(_package, ReleaseServer.PackageOf(files));
        _files.Prepare(_package);
    }

    [Fact]
    public void The_new_files_take_the_place_of_the_old_ones()
    {
        Prepare(("Sample.exe", "new program"), ("LICENSE.txt", "new license"), ("more.txt", "more"));
        Assert.Equal("old program", Read("Sample.exe"));

        Assert.True(_files.TryApply());
        _files.CleanUp();
        Assert.Equal(("new program", "new license", "more", "mine"), (Read("Sample.exe"), Read("LICENSE.txt"), Read("more.txt"), Read("mine.txt")));
        Assert.Equal(4, Count);
    }

    [Fact]
    public void Everything_stays_when_one_file_cannot_be_replaced()
    {
        Prepare(("Sample.exe", "new program"), ("LICENSE.txt", "new license"));
        using (File.Open(Path.Combine(_program, "Sample.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.False(_files.TryApply());
        _files.CleanUp();
        Assert.Equal(("old program", "old license"), (Read("Sample.exe"), Read("LICENSE.txt")));
        Assert.Equal(3, Count);
    }

    [Fact]
    public void What_an_earlier_replacement_left_is_never_put_back()
    {
        Write("Sample.exe.update-old", "much older");
        Prepare(("Sample.exe", "new program"));
        using (File.Open(Path.Combine(_program, "Sample.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.False(_files.TryApply());
        Assert.Equal("old program", Read("Sample.exe"));
    }

    [Fact]
    public void What_a_power_cut_left_halfway_is_put_back()
    {
        File.Move(Path.Combine(_program, "Sample.exe"), Path.Combine(_program, "Sample.exe.update-old"));
        Write("LICENSE.txt.update-old", "older license");
        _files.Repair();
        Assert.Equal(("old program", "old license"), (Read("Sample.exe"), Read("LICENSE.txt")));

        File.Move(Path.Combine(_program, "Sample.exe"), Path.Combine(_program, "Sample.exe.update-old"));
        _files.CleanUp();
        Assert.Equal("old program", Read("Sample.exe"));
        Assert.Equal(3, Count);
    }

    [Fact]
    public void A_version_that_does_not_start_leaves_its_place()
    {
        Prepare(("Sample.exe", "new program"), ("more.txt", "more"));
        Assert.True(_files.TryApply());
        _files.PutBack();
        Assert.Equal("old program", Read("Sample.exe"));
        Assert.Equal(3, Count);
    }

    [Fact]
    public void A_file_that_does_not_change_is_not_touched()
    {
        Prepare(("Sample.exe", "new program"), ("LICENSE.txt", "old license"));
        Assert.False(File.Exists(Path.Combine(_program, "LICENSE.txt.update-new")));
        Assert.True(File.Exists(Path.Combine(_program, "Sample.exe.update-new")));
    }

    [Fact]
    public void A_renamed_program_keeps_its_name()
    {
        Write("Mine.exe", "old program");
        var files = new ProgramFiles(_program, "Mine.exe");
        File.WriteAllBytes(_package, ReleaseServer.PackageOf(("Sample.exe", "new program")));
        files.Prepare(_package);
        Assert.True(files.TryApply());
        Assert.Equal(("new program", "old program"), (Read("Mine.exe"), Read("Sample.exe")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_mark_is_replaced_but_never_added(bool isThere)
    {
        if (isThere) Write("mark.txt", "old mark");
        File.WriteAllBytes(_package, ReleaseServer.PackageOf(("Sample.exe", "new program"), ("mark.txt", "new mark")));
        var files = new ProgramFiles(_program, neverAdded: "mark.txt");
        files.Prepare(_package);
        Assert.True(files.TryApply());
        Assert.Equal("new program", Read("Sample.exe"));
        Assert.Equal(isThere, File.Exists(Path.Combine(_program, "mark.txt")));
        if (isThere) Assert.Equal("new mark", Read("mark.txt"));
    }

    [Theory]
    [InlineData("../Sample.exe")]
    [InlineData("sub/Sample.exe")]
    [InlineData("readme.txt")]
    public void An_unexpected_package_leaves_nothing(string name)
    {
        Assert.Throws<InvalidDataException>(() => Prepare((name, "x")));
        Assert.Equal(3, Count);
        Assert.Single(Directory.GetDirectories(_folder.Root));
    }

    public void Dispose() => _folder.Dispose();
}
