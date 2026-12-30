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
        Assert.Throws<DocumentException>(() => document.Add(new MemoryStream(Samples.Page()[..^2000]), mustBeWhole: true, cancellation: Token));
        Assert.Equal([1], Ids(document));
        Assert.Equal(before, FilesLeft());
    }

    [Fact]
    public void A_picture_cut_before_its_end_is_taken_and_said_to_be_so()
    {
        using var document = Scan(0);
        document.Add(new MemoryStream(Samples.Page()[..^2000]), cancellation: Token);
        using var open = document.Open();
        Assert.True(open.IsIncomplete(0));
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
    public void A_page_outlives_the_loss_of_its_correction()
    {
        string correction = "";
        var id = Stop(document =>
        {
            var before = FilesLeft();
            document.Correct(document.Pages[0], new MemoryStream(Samples.Page()), new(0, 0, 0.5, 0.5), Token);
            correction = Path.GetFileName(FilesLeft().Except(before).Single(f => new FileInfo(f).Length == Samples.Page().Length));
        });
        File.Delete(FilesLeft().Single(f => Path.GetFileName(f) == correction));
        using var found = Store().Resume(id)!;
        Assert.Equal([1, 2, 3], Ids(found));
        Assert.Empty(found.Pages[0].Patches);
        using var open = found.Open();
        Assert.StartsWith("RGB", Corners(open, 0), StringComparison.Ordinal);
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
        // Away for a month before the app starts again: it is offered all the same.
        Time.Now += TimeSpan.FromDays(30);
        Assert.Single(Store().FindUnfinished());
        Time.Now += TimeSpan.FromDays(days);
        Assert.Equal(offered, Store().FindUnfinished().Count);
        Assert.Equal(offered == 0, FilesLeft().Length == 0);
    }

    [Fact]
    public void The_seven_days_start_afresh_once_it_is_resumed()
    {
        var id = Stop(_ => { });
        Assert.Single(Store().FindUnfinished());
        Time.Now += TimeSpan.FromDays(6);
        string[] kept;
        using (Store().Resume(id)) kept = FilesLeft();
        Assert.DoesNotContain(kept, f => f.EndsWith("offered", StringComparison.Ordinal));
    }

    [Fact]
    public void A_closed_document_is_not_offered_when_the_app_stops_while_it_prints()
    {
        var document = Scan(1);
        using var open = document.Open();
        document.Dispose();
        Assert.DoesNotContain(FilesLeft(), f => Path.GetFileName(f).StartsWith("document.json", StringComparison.Ordinal));
        Assert.Contains(FilesLeft(), f => f.EndsWith(".page", StringComparison.Ordinal));
    }

    [Fact]
    public void What_is_not_ours_is_left_alone()
    {
        var elsewhere = Directory.CreateDirectory(Folder["elsewhere"]).FullName;
        File.WriteAllText(Path.Combine(elsewhere, "letter.txt"), "mine");
        Directory.CreateDirectory(Folder["work/holidays"]);
        File.WriteAllText(Folder["work/holidays/photo.txt"], "mine");
        var link = Path.Combine(Folder["work"], Guid.NewGuid().ToString("N"));
        using (var make = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, elsewhere]) { RedirectStandardOutput = true })!) make.WaitForExit();
        Assert.True(Directory.Exists(link));

        Assert.Empty(Store().FindUnfinished());
        Store().Discard(Path.GetFileName(link));
        Assert.Null(Store().Resume(Path.GetFileName(link)));

        Assert.Equal(["letter.txt"], Directory.GetFileSystemEntries(elsewhere).Select(Path.GetFileName));
        Assert.True(File.Exists(Folder["work/holidays/photo.txt"]));
        Directory.Delete(link);
    }

    [Fact]
    public void A_lost_password_does_not_cost_the_other_pages()
    {
        var id = Stop(AddProtected);
        Assert.True(Assert.Single(Store().FindUnfinished()).NeedsPassword);
        Assert.Throws<DocumentException>(() => Store().Resume(id, [""]));
        using var found = Store().Resume(id, ["no"], withoutLocked: true)!;
        Assert.Equal([1, 2, 3], Ids(found));
        using var open = found.Open();
        Assert.Equal("RGBk", Corners(open, 2));
    }

    [Fact]
    public void An_empty_password_does_not_stop_the_others_from_being_tried()
    {
        var id = Stop(AddProtected);
        using var found = Store().Resume(id, ["", "open sesame"])!;
        Assert.True(found.Pages.Length > 3);
    }

    [Fact]
    public void A_protected_file_that_was_removed_asks_nothing()
    {
        var id = Stop(document =>
        {
            AddProtected(document);
            document.Undo();
        });
        Assert.False(Assert.Single(Store().FindUnfinished()).NeedsPassword);
        using var found = Store().Resume(id)!;
        Assert.Equal([1, 2, 3], Ids(found));
    }

    [Fact]
    public void A_document_in_use_is_not_told_as_gone()
    {
        using var document = Scan(1);
        var id = Path.GetFileName(Directory.GetDirectories(Folder["work"]).Single());
        Assert.ThrowsAny<IOException>(() => Store().Resume(id));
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

    private static void AddProtected(WorkingDocument document)
    {
        using var file = File.OpenRead(Samples.Document("password.pdf"));
        document.Add(file, password: "open sesame", cancellation: Token);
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
