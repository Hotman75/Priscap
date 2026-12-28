using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

public sealed class WorkFileTests : EditingTest
{
    [Fact]
    public void Nothing_is_left_once_closed()
    {
        using (var document = Scan(3))
        {
            document.Delete(Set(2));
            using var open = document.Open();
            Corners(open);
            Assert.NotEmpty(FilesLeft());
        }
        Assert.Empty(FilesLeft());
        Assert.Empty(Reported);
    }

    [Fact]
    public void Closing_waits_for_what_still_draws()
    {
        var document = Scan(1);
        var open = document.Open();
        document.Dispose();
        document.Dispose();
        Assert.Equal("RGBk", Corners(open));
        Assert.Throws<ObjectDisposedException>(document.Open);
        Assert.Throws<ObjectDisposedException>(() => Add(document, 2));
        open.Dispose();
        open.Dispose();
        Assert.Empty(FilesLeft());
    }

    [Fact]
    public void A_file_that_cannot_be_used_changes_nothing()
    {
        using var document = Scan(1);
        var before = FilesLeft();
        Assert.Throws<DocumentException>(() => document.Add(new MemoryStream("not a page"u8.ToArray()), cancellation: Token));
        Assert.Throws<DocumentException>(() => document.Add(new MemoryStream(), cancellation: Token));
        Assert.Equal([1], Ids(document));
        Assert.Equal(before, FilesLeft());
    }

    [Fact]
    public void A_canceled_copy_leaves_no_file()
    {
        using var document = Scan(1);
        var before = FilesLeft();
        Assert.Throws<OperationCanceledException>(() => document.Add(new MemoryStream(Samples.Page()), cancellation: new(canceled: true)));
        Assert.Equal(before, FilesLeft());
    }

    [Fact]
    public void A_change_that_cannot_be_written_is_not_made()
    {
        using var document = Scan(2);
        var list = FilesLeft().Single(f => f.EndsWith("document.json", StringComparison.Ordinal));
        using (File.Open(list, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Record.Exception(() => document.Delete(Set(1)));
            Assert.True(error is IOException or UnauthorizedAccessException, $"{error}");
            Assert.Equal([1, 2], Ids(document));
            Assert.Equal(EditKind.Add, document.NextUndo);
        }
        document.Delete(Set(1));
        Assert.Equal([2], Ids(document));
    }

    [Fact]
    public void An_open_document_is_not_offered_again()
    {
        using var document = Scan(1);
        Assert.Empty(Store().FindUnfinished());
        Add(document, 2);
        Assert.Equal(2, document.Pages.Length);
    }

    [Fact]
    public void Pages_can_be_added_from_several_threads()
    {
        using var document = Store().Create("Scan");
        Parallel.For(0, 24, n => Add(document, n));
        Assert.Equal(Enumerable.Range(1, 24), Ids(document));
        using var open = document.Open();
        Assert.All(Enumerable.Range(0, 24), i => Assert.StartsWith("RGB", Corners(open, i), StringComparison.Ordinal));
    }

    [Fact]
    public void Changes_are_found_again()
    {
        var id = Stop(document =>
        {
            document.Turn(Set(1), 1);
            document.Crop(Set(2), new(0, 0, 0.5, 0.5));
            document.Straighten(Set(3), -2.5);
            document.Move(Set(3), 1);
        });
        using var found = Store().Resume(id)!;
        Assert.Equal(
            [
                new(3, 2, 0, new() { Slant = -2.5 }),
                new(1, 0, 0, new() { Turns = 1 }),
                new(2, 1, 0, new() { Crop = new(0, 0, 0.5, 0.5) }),
            ], found.Pages);
        Assert.Null(found.NextUndo);
        Add(found, 4);
        Assert.Equal([3, 1, 2, 4], Ids(found));
    }

    [Fact]
    public void An_unfinished_document_can_be_thrown_away()
    {
        var id = Stop(_ => { });
        Store().Discard(id);
        Assert.Empty(FilesLeft());
        Assert.Null(Store().Resume(id));
    }

    [Theory]
    [InlineData(6.9, 1)]
    [InlineData(7.1, 0)]
    public void Without_an_answer_it_is_erased_after_seven_days(double days, int offered)
    {
        Stop(_ => { });
        Time.Now += TimeSpan.FromDays(days);
        Assert.Equal(offered, Store().FindUnfinished().Count);
        Assert.Equal(offered == 0, FilesLeft().Length == 0);
    }

    [Fact]
    public void A_document_without_pages_is_not_worth_offering()
    {
        Stop(document => document.Delete(Set(1, 2, 3)));
        Assert.Empty(Store().FindUnfinished());
        Assert.Empty(FilesLeft());
    }

    [Theory]
    [InlineData("{ damaged")]
    [InlineData("""{"version":1,"data":{"name":"x","changed":"2026-01-01T00:00:00Z","files":[],"pages":[{"id":1,"file":3,"index":0,"turns":0,"slant":0}]}}""")]
    [InlineData("""{"version":1,"data":{"name":"x","changed":"2026-01-01T00:00:00Z","files":[{"name":"../../x","isProtected":false,"sizes":[]}],"pages":[]}}""")]
    [InlineData("""{"version":1,"data":{"name":"x"}}""")]
    public void A_damaged_list_is_not_offered_but_its_pages_wait_a_week(string content)
    {
        var id = Stop(_ => { });
        File.WriteAllText(FilesLeft().Single(f => f.EndsWith("document.json", StringComparison.Ordinal)), content);
        Assert.Empty(Store().FindUnfinished());
        Assert.Empty(Store().FindUnfinished());
        Assert.Null(Store().Resume(id));
        Assert.Equal(3, FilesLeft().Count(f => f.EndsWith(".page", StringComparison.Ordinal)));
        Time.Now += TimeSpan.FromDays(8);
        Assert.Empty(Store().FindUnfinished());
        Assert.Empty(FilesLeft());
    }

    [Fact]
    public void What_could_not_be_erased_is_erased_at_the_next_start()
    {
        var document = Scan(2);
        using (File.Open(FilesLeft().First(f => f.EndsWith(".page", StringComparison.Ordinal)), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) document.Dispose();
        Assert.NotEmpty(FilesLeft());
        Assert.NotEmpty(Reported);
        Assert.Empty(Store().FindUnfinished());
        Assert.Empty(FilesLeft());
    }

    [Theory]
    [InlineData("..")]
    [InlineData("")]
    [InlineData("../other")]
    public void Only_an_identifier_leads_to_a_folder(string id)
    {
        Stop(_ => { });
        var before = FilesLeft();
        Store().Discard(id);
        Assert.Null(Store().Resume(id));
        Assert.Equal(before, FilesLeft());
    }

    /// <summary>The folder as it is when the app is stopped at that moment.</summary>
    private string Stop(Action<WorkingDocument> before)
    {
        using var document = Scan(3);
        before(document);
        var folder = Directory.GetDirectories(Folder["work"]).Single();
        var copy = Folder["copy"];
        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(folder).Where(f => Path.GetFileName(f) != "in-use")) File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        document.Dispose();
        Directory.Move(copy, folder);
        return Path.GetFileName(folder);
    }
}
