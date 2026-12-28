using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

public sealed class HistoryTests : EditingTest
{
    [Fact]
    public void Undoing_everything_gives_back_each_step()
    {
        using var document = Scan(3);
        document.Turn(Set(1, 2), 1);
        document.Move(Set(3), 1);
        document.Delete(Set(2));
        List<IReadOnlyList<Pages.EditedPage>> seen = [document.Pages];
        while (document.NextUndo is not null)
        {
            document.Undo();
            seen.Add(document.Pages);
        }
        Assert.Empty(document.Pages);
        foreach (var pages in seen.AsEnumerable().Reverse().Skip(1))
        {
            document.Redo();
            Assert.Equal(pages, document.Pages);
        }
        Assert.Null(document.NextRedo);
    }

    [Fact]
    public void A_new_change_forgets_what_was_undone()
    {
        using var document = Scan(2);
        document.Delete(Set(1));
        document.Undo();
        document.Turn(Set(2), 1);
        Assert.Null(document.NextRedo);
    }

    [Fact]
    public void A_change_that_changes_nothing_is_not_a_step()
    {
        using var document = Scan(2);
        document.Move(Set(1), 2);
        document.Delete(Set(99));
        document.Straighten(Set(1), 0);
        Assert.Equal(EditKind.Add, document.NextUndo);
    }

    [Fact]
    public void Undo_and_redo_with_nothing_left_do_nothing()
    {
        using var document = Store().Create("Empty");
        document.Undo();
        document.Redo();
        Assert.Empty(document.Pages);
    }

    [Fact]
    public void An_identifier_is_never_given_twice()
    {
        using var document = Scan(2);
        document.Undo();
        Add(document, 3);
        Assert.Equal([1, 3], Ids(document));
    }

    [Fact]
    public void An_open_copy_does_not_follow_the_changes()
    {
        using var document = Scan(2);
        using var open = document.Open();
        document.Delete(Set(1, 2));
        Assert.Equal(2, open.PageCount);
        Assert.Equal("RGBk", Corners(open));
    }
}
