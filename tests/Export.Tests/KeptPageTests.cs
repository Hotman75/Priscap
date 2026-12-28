using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

/// <summary>PDF pages go to the new file without being drawn.</summary>
public sealed class KeptPageTests : ExportTest
{
    [Theory]
    [InlineData("form.pdf")]
    [InlineData("text-embedded.pdf")]
    [InlineData("mixed-sizes.pdf")]
    public void An_untouched_pdf_is_copied_byte_for_byte(string name)
    {
        using var work = Import(name);
        using var document = work.Open();
        Assert.Equal(File.ReadAllBytes(Samples.Document(name)), Pdf(document));
    }

    [Theory]
    [InlineData("text-embedded.pdf")]
    [InlineData("form.pdf")]
    [InlineData("annotations.pdf")]
    [InlineData("crop-box.pdf")]
    [InlineData("rotated.pdf")]
    [InlineData("layers.pdf")]
    [InlineData("transparency.pdf")]
    [InlineData("mixed-sizes.pdf")]
    public void Pages_mixed_with_a_scan_look_the_same(string name)
    {
        using var work = Import(name);
        Add(work, 5, at: 0);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, new(), out var result));
        Assert.Equal(0, result.PagesDrawn);
        AssertSamePages(document, copy);
    }

    [Theory]
    [InlineData("crop-box.pdf", 1)]
    [InlineData("rotated.pdf", 1)]
    [InlineData("text-embedded.pdf", 3)]
    [InlineData("mixed-sizes.pdf", 2)]
    public void Pages_are_cropped_and_turned_without_being_drawn(string name, int turns)
    {
        using var work = Import(name);
        var all = Set(Ids(work));
        work.Crop(all, new CropBox(0.25, 0.125, 0.5, 0.5));
        work.Turn(all, turns);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, new(), out var result));
        Assert.Equal(0, result.PagesDrawn);
        Assert.Equal(document.PageCount, copy.PageCount);
        for (var i = 0; i < copy.PageCount; i++)
        {
            Assert.Equal(document.GetPageSize(i).Width, copy.GetPageSize(i).Width, 0.05);
            Assert.Equal(document.GetPageSize(i).Height, copy.GetPageSize(i).Height, 0.05);
            // The crop falls between two pixels: edges move by less than one.
            Assert.InRange(Distance(document.Draw(i, 144), copy.Draw(i, 144)), 0, 3.5);
        }
    }

    [Fact]
    public void Pages_of_several_files_come_out_in_their_order()
    {
        using var work = Import("mixed-sizes.pdf");
        for (var n = 1; n <= 3; n++) Add(work, 10 * n, at: 2 * n - 1);
        work.Move(Set(Ids(work)[^1]), Ids(work)[0]);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document));
        AssertSamePages(document, copy);
    }

    [Fact]
    public void One_page_can_be_written_twice_from_the_same_document()
    {
        using var work = Import("mixed-sizes.pdf");
        work.Delete(Set(Ids(work)[0]));
        using var document = work.Open();
        using var first = Reopen(Pdf(document));
        using var second = Reopen(Pdf(document));
        AssertSamePages(first, second);
        AssertSamePages(document, second);
    }

    [Fact]
    public void Pages_of_a_locked_file_can_be_read_without_its_password()
    {
        using var work = Store().Create("Locked");
        using (var file = File.OpenRead(Samples.Document("password.pdf")))
            work.Add(file, password: "open sesame", cancellation: Token);
        Add(work, 1);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document));
        AssertSamePages(document, copy);
    }

    [Fact]
    public void A_hidden_layer_stays_hidden()
    {
        using var work = Import("hidden-layer.pdf");
        Add(work, 1);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, new(), out var result));
        // The page without layers is kept.
        Assert.Equal(1, result.PagesDrawn);
        for (var i = 0; i < 2; i++) Assert.InRange(Distance(document.Draw(i, 72), copy.Draw(i, 72)), 0, 1);
    }

    [Theory]
    [InlineData(PdfQuality.Original)]
    [InlineData(PdfQuality.Small)]
    public void An_untouched_file_keeps_its_layers(PdfQuality quality)
    {
        using var document = OpenFixture("hidden-layer.pdf");
        Assert.Equal(File.ReadAllBytes(Samples.Document("hidden-layer.pdf")), Pdf(document, new(quality)));
    }

    [Fact]
    public void Losing_the_password_is_told()
    {
        using var work = Store().Create("Locked");
        using (var file = File.OpenRead(Samples.Document("password.pdf")))
            work.Add(file, password: "open sesame", cancellation: Token);
        using (var alone = work.Open())
        {
            _ = Pdf(alone, new(), out var whole);
            Assert.False(whole.LosesPassword);
        }
        work.Turn(Set(Ids(work)), 1);
        using var turned = work.Open();
        _ = Pdf(turned, new(), out var result);
        Assert.True(result.LosesPassword);
    }

    private static void AssertSamePages(Documents.IOpenDocument expected, Documents.IOpenDocument actual)
    {
        Assert.Equal(expected.PageCount, actual.PageCount);
        for (var i = 0; i < expected.PageCount; i++)
        {
            Assert.Equal(expected.GetPageSize(i).Width, actual.GetPageSize(i).Width, 0.01);
            Assert.Equal(expected.GetPageSize(i).Height, actual.GetPageSize(i).Height, 0.01);
            // A picture is not smoothed in the same way inside of a PDF as alone.
            var tolerance = expected.GetResolution(i) is null ? 0.001 : 0.2;
            Assert.InRange(Distance(expected.Draw(i, 200), actual.Draw(i, 200)), 0, tolerance);
        }
    }
}
