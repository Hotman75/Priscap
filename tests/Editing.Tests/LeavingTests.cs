using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

/// <summary>The app closes, or stops, with a document that was saved or not.</summary>
public sealed class LeavingTests : EditingTest
{
    [Fact]
    public void What_was_not_saved_is_offered_at_the_next_start()
    {
        Scan(2).Leave();

        var left = Assert.Single(Store().FindUnfinished());
        Assert.Equal(2, left.PageCount);
        using var again = Store().Resume(left.Id)!;
        Assert.Equal(2, again.Pages.Length);
    }

    [Fact]
    public void What_was_saved_is_erased()
    {
        var document = Scan(2);
        document.MarkSaved(document.Pages);
        document.Leave();

        Assert.Empty(FilesLeft());
    }

    [Fact]
    public void An_empty_document_leaves_nothing()
    {
        var document = Scan(1);
        document.Delete(Set(1));
        document.Leave();

        Assert.Empty(FilesLeft());
    }

    [Fact]
    public void After_a_forced_stop_a_saved_document_is_not_offered_but_a_later_change_is()
    {
        var document = Scan(2);
        document.MarkSaved(document.Pages);
        Assert.True(document.IsSaved);
        Assert.False(IsListed());

        document.Turn(Set(1), 1);
        Assert.False(document.IsSaved);
        Assert.True(IsListed());

        document.Undo();
        Assert.True(document.IsSaved);
        Assert.False(IsListed());
        document.Dispose();
    }

    [Fact]
    public void Pages_changed_while_they_were_saved_are_not_saved()
    {
        using var document = Scan(2);
        var written = document.Pages;
        document.Delete(Set(2));
        document.MarkSaved(written);

        Assert.False(document.IsSaved);
        Assert.True(IsListed());
    }

    [Fact]
    public void Leaving_while_something_draws_keeps_the_files()
    {
        var document = Scan(1);
        using (var drawn = document.Open())
        {
            document.Leave();
            document.Dispose();
            Assert.Equal(1, drawn.PageCount);
        }
        Assert.Single(Store().FindUnfinished());
    }

    [Fact]
    public void A_page_can_be_looked_at_as_it_came()
    {
        using var document = Scan(1);
        document.Crop(Set(1), new CropBox(0, 0, 0.5, 0.5));

        using var before = document.Open([document.Pages[0] with { Geometry = PageGeometry.AsIs }]);
        using var now = document.Open();
        Assert.Equal(now.GetPageSize(0).Width * 2, before.GetPageSize(0).Width, 3);
    }

    /// <summary>The list of pages is what brings a document back.</summary>
    private bool IsListed() => FilesLeft().Any(f => f.EndsWith("document.json", StringComparison.Ordinal));
}
