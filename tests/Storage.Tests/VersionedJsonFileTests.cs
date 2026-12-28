using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.Storage.Tests;

public sealed class VersionedJsonFileTests : IDisposable
{
    private sealed record Note(string Text);

    private readonly TemporaryFolder _folder = new();
    private readonly List<Exception> _reported = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void What_is_written_is_read_back()
    {
        Open().Write(new Note("hello"));
        Assert.Equal(new Note("hello"), Open().Read());
        Assert.Equal([_folder["note.json"]], Directory.GetFiles(_folder.Root));
    }

    [Fact]
    public void A_missing_file_has_no_content() => Assert.Null(Open().Read());

    [Fact]
    public void A_folder_out_of_reach_is_not_taken_for_a_first_start()
    {
        var file = new VersionedJsonFile<Note>(Path.Combine(_folder["gone"], "note.json"), 1, _reported.Add);
        Assert.Null(file.Read());
        Assert.True(file.IsUnread);
    }

    [Theory]
    [InlineData("{ damaged")]
    [InlineData("""{"version":99,"data":{"text":"from the future"}}""")]
    [InlineData("""{"version":1}""")]
    public void An_unreadable_file_is_kept_aside(string content)
    {
        File.WriteAllText(_folder["note.json"], content);
        Assert.Null(Open().Read());
        Assert.Single(_reported);
        Open().Write(new Note("new"));
        Assert.Equal(content, File.ReadAllText(_folder["note.json.unreadable"]));
        Assert.Equal(new Note("new"), Open().Read());
    }

    [Fact]
    public void A_locked_file_stays_in_place()
    {
        Open().Write(new Note("kept"));
        using (File.Open(_folder["note.json"], FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Null(Open().Read());
        Assert.Single(_reported);
        Assert.Equal(new Note("kept"), Open().Read());
    }

    [Fact]
    public void A_file_that_was_locked_is_set_aside_rather_than_overwritten()
    {
        Open().Write(new Note("kept"));
        var file = Open();
        using (File.Open(_folder["note.json"], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(file.Read());
            Assert.True(file.IsUnread);
            Assert.Throws<IOException>(() => file.Write(new Note("new")));
        }
        file.Write(new Note("new"));
        Assert.Equal(new Note("new"), Open().Read());
        Assert.Contains("kept", File.ReadAllText(_folder["note.json.unreadable"]), StringComparison.Ordinal);
    }

    private VersionedJsonFile<Note> Open() => new(_folder["note.json"], 1, _reported.Add);
}
