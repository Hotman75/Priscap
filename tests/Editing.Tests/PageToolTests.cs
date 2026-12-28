using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

public sealed class PageToolTests : EditingTest
{
    [Theory]
    [InlineData(new[] { 4 }, 2, new[] { 1, 4, 2, 3, 5 })]
    [InlineData(new[] { 1 }, null, new[] { 2, 3, 4, 5, 1 })]
    [InlineData(new[] { 5, 1 }, 3, new[] { 2, 1, 5, 3, 4 })]
    [InlineData(new[] { 2, 4 }, 4, new[] { 1, 3, 2, 4, 5 })]
    [InlineData(new[] { 2 }, 99, new[] { 1, 3, 4, 5, 2 })]
    public void Pages_are_moved(int[] moved, int? before, int[] expected)
    {
        using var document = Scan(5);
        document.Move(Set(moved), before);
        Assert.Equal(expected, Ids(document));
        AssertUndone(document, EditKind.Move, [1, 2, 3, 4, 5]);
    }

    [Theory]
    [InlineData(1, "BRkG", 300, 200)]
    [InlineData(2, "kBGR", 200, 300)]
    [InlineData(-1, "GkRB", 300, 200)]
    [InlineData(4, "RGBk", 200, 300)]
    public void A_page_is_turned(int turns, string corners, double width, double height)
    {
        using var document = Scan(1);
        document.Turn(Set(1), turns);
        using var open = document.Open();
        Assert.Equal(new PageSize(width, height), open.GetPageSize(0));
        Assert.Equal(corners, Corners(open));
        if (turns != 4) AssertUndone(document, EditKind.Turn, [1]);
    }

    [Fact]
    public void Pages_are_deleted()
    {
        using var document = Scan(4);
        document.Delete(Set(2, 3));
        Assert.Equal([1, 4], Ids(document));
        AssertUndone(document, EditKind.Delete, [1, 2, 3, 4]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_page_is_cropped_where_the_box_was_drawn(int turns)
    {
        using var document = Scan(1);
        document.Turn(Set(1), turns);
        using var whole = document.Open();
        document.Crop(Set(1), new(0.1, 0.2, 0.5, 0.7));
        using var cropped = document.Open();

        var before = whole.Draw(0, 72);
        var after = cropped.Draw(0, 72);
        Assert.Equal((before.Width / 2, before.Height * 7 / 10), (after.Width, after.Height));
        foreach (var (x, y) in new[] { (10, 10), (after.Width - 10, 10), (10, after.Height - 10), (after.Width - 10, after.Height - 10) })
        {
            var (expected, actual) = (before.At(x + before.Width / 10, y + before.Height / 5), after.At(x, y));
            Assert.InRange(Math.Abs(expected.R - actual.R) + Math.Abs(expected.G - actual.G) + Math.Abs(expected.B - actual.B), 0, 6);
        }
        AssertUndone(document, EditKind.Crop, [1]);
    }

    [Fact]
    public void What_is_cropped_away_is_not_drawn_around_the_page()
    {
        using var document = Scan(1);
        document.Crop(Set(1), new(0.25, 0.25, 0.5, 0.5));
        using var open = document.Open();
        var sheet = Sheet.Blank(300, 300);
        open.DrawPage(0, sheet, System.Numerics.Matrix3x2.CreateTranslation(100, 50), sheet.Whole(), Token);

        for (var y = 0; y < 300; y++)
            for (var x = 0; x < 300; x++)
                if (x is < 100 or >= 200 || y is < 50 or >= 200) Assert.Equal((255, 255, 255), sheet.At(x, y));
        Assert.NotEqual((255, 255, 255), sheet.At(100, 50));
        Assert.NotEqual((255, 255, 255), sheet.At(199, 199));
    }

    [Fact]
    public void A_page_is_straightened_around_its_center()
    {
        using var document = Scan(1);
        document.Straighten(Set(1), 10);
        using var open = document.Open();
        var image = open.Draw(0, 72);

        Assert.Equal((200, 300), (image.Width, image.Height));
        // Clockwise: the limit between the two upper colors leans to the right above the center.
        Assert.True(image.At(110, 50) is (> 200, _, _), "Red goes over the middle.");
        Assert.True(image.At(125, 50) is (_, > 200, _), "Green begins further.");
        Assert.Equal((255, 255, 255), image.At(0, 0));
        AssertUndone(document, EditKind.Straighten, [1]);
    }

    [Fact]
    public void Two_files_are_merged()
    {
        using var document = Scan(2);
        using (var file = File.OpenRead(Samples.Document("mixed-sizes.pdf"))) document.Add(file, at: 1, cancellation: Token);
        using var merged = document.Open();
        using var original = DocumentOpener.Open(Samples.Document("mixed-sizes.pdf"), cancellation: Token);

        Assert.Equal(2 + original.PageCount, merged.PageCount);
        for (var i = 0; i < original.PageCount; i++) Sheet.AssertSame(original.Draw(i, 40), merged.Draw(i + 1, 40));
        AssertUndone(document, EditKind.Add, [1, 2]);
    }

    [Fact]
    public void Some_pages_are_split_away()
    {
        using var document = Scan(4);
        using var part = document.Open(Set(4, 2, 99));
        Assert.Equal(2, part.PageCount);
        Assert.InRange(part.Draw(0, 72).At(180, 280).R, Samples.Gray(2) - 2, Samples.Gray(2) + 2);
        Assert.InRange(part.Draw(1, 72).At(180, 280).R, Samples.Gray(4) - 2, Samples.Gray(4) + 2);
        Assert.Equal([1, 2, 3, 4], Ids(document));
    }

    [Theory]
    [InlineData(-0.1, 0, 0.5, 0.5)]
    [InlineData(0.6, 0, 0.5, 0.5)]
    [InlineData(0, 0, 0.001, 1)]
    [InlineData(0, 0, double.NaN, 1)]
    public void A_box_out_of_the_page_is_refused(double left, double top, double width, double height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CropBox(left, top, width, height));

    private static void AssertUndone(WorkingDocument document, EditKind kind, int[] ids)
    {
        var edited = document.Pages;
        Assert.Equal(kind, document.NextUndo);
        document.Undo();
        Assert.Equal(ids, Ids(document));
        Assert.Equal(kind, document.NextRedo);
        document.Redo();
        Assert.Equal(edited, document.Pages);
    }
}
