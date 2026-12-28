using PrinterApp.App.Work;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class SaveTracesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly string _documents;
    private readonly SaveTraces _traces;

    public SaveTracesTests()
    {
        _documents = Directory.CreateDirectory(Path.Combine(_folder.Root, "documents")).FullName;
        _traces = new(Path.Combine(_folder.Root, "saving"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Removes_what_a_forced_stop_left()
    {
        var part = Left(SaveTraces.NewPart());

        SaveTraces.Clean(_traces.FindLeft(), Assert.Null);

        Assert.False(File.Exists(part));
        Assert.Empty(_traces.FindLeft());
    }

    [Fact]
    public void Never_removes_a_file_that_the_app_has_not_named()
    {
        var mine = Left("Letter.pdf");

        SaveTraces.Clean(_traces.FindLeft(), Assert.Null);

        Assert.True(File.Exists(mine));
        Assert.Empty(_traces.FindLeft());
    }

    [Fact]
    public void Waits_for_a_drive_that_is_unplugged()
    {
        _traces.Note(Path.Combine(_folder.Root, "drive", SaveTraces.NewPart()));

        SaveTraces.Clean(_traces.FindLeft(), Assert.Null);

        Assert.Single(_traces.FindLeft());
    }

    [Fact]
    public void Goes_on_after_a_file_that_cannot_be_removed()
    {
        string[] parts = [Left(SaveTraces.NewPart()), Left(SaveTraces.NewPart()), Left(SaveTraces.NewPart())];
        var failures = new List<Exception>();

        using (File.Open(_traces.FindLeft()[0], FileMode.Open, FileAccess.Read, FileShare.None)) SaveTraces.Clean(_traces.FindLeft(), failures.Add);

        Assert.Single(failures);
        Assert.Single(parts, File.Exists);
        Assert.Single(_traces.FindLeft());
    }

    [Fact]
    public void Leaves_no_trace_once_the_file_is_done()
    {
        var part = Left(SaveTraces.NewPart());

        _traces.Forget(part);

        Assert.Empty(_traces.FindLeft());
    }

    private string Left(string name)
    {
        var part = Path.Combine(_documents, name);
        _traces.Note(part);
        File.WriteAllText(part, "half");
        return part;
    }
}
