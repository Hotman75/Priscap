using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class FileSizeTests : ExportTest
{
    [Fact]
    public void A_file_that_fits_is_left_as_it_is()
    {
        using var work = Scan(2);
        using var document = work.Open();
        var whole = Pdf(document);
        var pdf = Pdf(document, new(MaximumBytes: whole.Length + 1000), out var result);
        Assert.Equal((0, true), (result.PagesDrawn, result.Fits));
        Assert.Equal(whole.Length, pdf.Length);
    }

    [Theory]
    [InlineData(0.7)]
    [InlineData(0.3)]
    [InlineData(0.1)]
    public void The_size_that_was_asked_for_is_held(double part)
    {
        using var work = Photos(3);
        using var document = work.Open();
        var maximum = (long)(Pdf(document).Length * part);
        var pdf = Pdf(document, new(MaximumBytes: maximum), out var result);
        Assert.True(result.Fits);
        Assert.InRange(pdf.Length, maximum / 5, maximum);
        using var copy = Reopen(pdf);
        Assert.Equal(3, copy.PageCount);
        Assert.Equal(document.GetPageSize(1), copy.GetPageSize(1));
    }

    [Fact]
    public void Only_heavy_pages_are_reduced()
    {
        using var work = Photos(1);
        Add(work, 1);
        Add(work, 2);
        using var document = work.Open();
        _ = Pdf(document, new(MaximumBytes: Pdf(document).Length / 3), out var result);
        Assert.Equal((true, 1), (result.Fits, result.PagesDrawn));
    }

    [Fact]
    public void Nothing_is_written_when_the_size_is_out_of_reach()
    {
        using var work = Photos(2);
        using var document = work.Open();
        _ = Pdf(document, new(MaximumBytes: 2000), out var result);
        Assert.False(result.Fits);
        Assert.True(result.Bytes > 2000);
        // What is announced can be reached.
        _ = Pdf(document, new(MaximumBytes: result.Bytes), out var next);
        Assert.True(next.Fits);
    }

    [Fact]
    public void The_smallest_size_is_never_more_than_that_of_the_untouched_file()
    {
        using var document = OpenFixture("annotations.pdf");
        var whole = Pdf(document).Length;
        _ = Pdf(document, new(MaximumBytes: whole - 1), out var result);
        Assert.False(result.Fits);
        Assert.InRange(result.Bytes, 1, whole);
    }

    [Fact]
    public void Each_quality_is_lighter_than_the_one_before()
    {
        using var work = Store().Create("Photos");
        work.Add(new MemoryStream(Noise(1650, 2300, 300)), cancellation: Token);
        using var document = work.Open();
        var original = Pdf(document).Length;
        var standard = Pdf(document, new(PdfQuality.Standard)).Length;
        var small = Pdf(document, new(PdfQuality.Small)).Length;
        Assert.True(original > standard && standard > small, $"{original}, {standard}, {small}");
    }

    [Theory]
    [InlineData(PdfQuality.Standard)]
    [InlineData(PdfQuality.Small)]
    public void Light_pages_keep_their_text(PdfQuality quality)
    {
        using var document = OpenFixture("text-embedded.pdf");
        Assert.Equal(File.ReadAllBytes(Samples.Document("text-embedded.pdf")), Pdf(document, new(quality)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PdfExportSettings.HighestMaximum + 1)]
    public void A_size_that_makes_no_sense_is_refused(long maximum)
    {
        using var document = OpenFixture("text-embedded.pdf");
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfExporter.Write(document, new(MaximumBytes: maximum), new MemoryStream(), Token));
    }

    private Editing.WorkingDocument Photos(int count)
    {
        var work = Store().Create("Photos");
        for (var i = 0; i < count; i++) work.Add(new MemoryStream(Noise()), cancellation: Token);
        return work;
    }
}
