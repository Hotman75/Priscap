using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Editing.Tests;

public sealed class CorrectionTests : EditingTest
{
    /// <summary>The top left quarter of the page.</summary>
    private static readonly PatchPlace Corner = new(0, 0, 0.5, 0.5);

    [Fact]
    public void A_picture_is_laid_where_it_was_asked_and_nowhere_else()
    {
        using var document = Scan(1);
        Assert.NotNull(document.Correct(document.Pages[0], White(), Corner, Token));
        Assert.Equal("WGBk", Look(document));
    }

    [Fact]
    public void It_is_undone_and_redone_in_one_step()
    {
        using var document = Scan(1);
        document.Correct(document.Pages[0], White(), Corner, Token);
        document.Undo();
        Assert.Equal("RGBk", Look(document));
        document.Redo();
        Assert.Equal("WGBk", Look(document));
    }

    [Theory]
    [InlineData(1, "BWkG")]
    [InlineData(2, "kBGW")]
    [InlineData(3, "GkWB")]
    public void It_follows_the_page_that_is_turned_afterwards(int turns, string expected)
    {
        using var document = Scan(1);
        document.Correct(document.Pages[0], White(), Corner, Token);
        document.Turn(Set(1), turns);
        Assert.Equal(expected, Look(document));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void It_is_laid_on_a_turned_page_as_it_is_seen(int turns)
    {
        using var document = Scan(1);
        document.Turn(Set(1), turns);
        var before = Look(document);
        document.Correct(document.Pages[0], White(), Corner, Token);
        Assert.Equal("W" + before[1..], Look(document));
    }

    [Fact]
    public void It_is_laid_on_a_straightened_and_cropped_page_as_it_is_seen()
    {
        using var document = Scan(1);
        document.Straighten(Set(1), 1.5);
        document.Crop(Set(1), new(0.1, 0.1, 0.8, 0.8));
        document.Correct(document.Pages[0], White(), Corner, Token);
        Assert.Equal("WGBk", Look(document));
    }

    [Fact]
    public void The_latest_is_on_top()
    {
        using var document = Scan(1);
        var once = document.Correct(document.Pages[0], White(), Corner, Token)!;
        document.Correct(once, new MemoryStream(Samples.Page()), Corner, Token);
        Assert.Equal(2, document.Pages[0].Patches.Length);
        Assert.NotEqual('W', Look(document)[0]);
    }

    [Fact]
    public void A_page_that_changed_meanwhile_is_left_alone()
    {
        using var document = Scan(1);
        var seen = document.Pages[0];
        document.Turn(Set(1), 1);
        var files = FilesLeft().Length;
        Assert.Null(document.Correct(seen, White(), Corner, Token));
        Assert.Equal(files, FilesLeft().Length);
        Assert.Equal(EditKind.Turn, document.NextUndo);
    }

    [Fact]
    public void A_corrected_page_is_no_longer_that_of_its_file()
    {
        using var document = Scan(2);
        document.Correct(document.Pages[0], White(), Corner, Token);
        using var opened = document.Open();
        Assert.Null(opened.GetOrigin(0));
        Assert.NotNull(opened.GetOrigin(1));
    }

    [Fact]
    public void It_is_found_again_after_a_forced_stop()
    {
        using var document = Scan(1);
        document.Turn(Set(1), 1);
        document.Correct(document.Pages[0], White(), Corner, Token);
        var manifest = Work.WorkManifest.Describe(document.Pages[0]);
        var read = new Work.WorkManifest("Scan", Time.Now, [new("a", false, [new(200, 300)]), new("b", false, [new(10, 10)])], [manifest]);
        Assert.True(read.IsSound());
        Assert.Equal(document.Pages[0].Patches[0], read.ReadPages()[0].Patches[0]);
    }

    [Theory]
    [InlineData(5, 1f)]
    [InlineData(1, float.NaN)]
    public void What_a_damaged_disk_says_of_it_is_not_believed(int file, float number)
    {
        var page = new Work.WorkManifest.Page(1, 0, 0, 0, 0, null, [new(file, [number, 0, 0, 1, 0, 0])]);
        Assert.False(new Work.WorkManifest("Scan", Time.Now, [new("a", false, [new(200, 300)]), new("b", false, [new(10, 10)])], [page]).IsSound());
    }

    private static string Look(WorkingDocument document)
    {
        using var opened = document.Open();
        return Corners(opened);
    }

    private static MemoryStream White()
    {
        var image = PixelImage.Create(200, 300, PixelFormat.Rgb24);
        image.Pixels.Span.Fill(255);
        var file = new MemoryStream();
        JpegEncoder.Encode(image, new(144, 95), file);
        file.Position = 0;
        return file;
    }
}
