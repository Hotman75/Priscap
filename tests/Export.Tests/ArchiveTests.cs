using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed partial class ArchiveTests : ExportTest
{
    private static readonly PdfExportSettings _archive = new() { IsArchive = true };

    [Fact]
    public void The_file_says_what_it_is_and_what_its_colors_mean()
    {
        using var work = Scan(2);
        using var document = work.Open();
        var pdf = Pdf(document, _archive, out var result);
        Assert.Equal(0, result.PagesDrawn);
        Assert.True(pdf.AsSpan().StartsWith((byte[])[.. "%PDF-1.7\n%"u8, 0xE2]));
        foreach (var part in (string[])["<pdfaid:part>2<", "<pdfaid:conformance>B<", "/S /GTS_PDFA1", "/DestOutputProfile", "/ID [<", "acsp"])
            Assert.True(Contains(pdf, part), part);
        // Nothing that is not allowed, nor that tells where the pages come from.
        foreach (var part in (string[])["/Encrypt", "/Producer", "/Creator", "/CreationDate", "/Interpolate", "/JavaScript"]) Assert.False(Contains(pdf, part), part);
        var trailer = Encoding.Latin1.GetString(pdf)[pdf.AsSpan().LastIndexOf("trailer"u8)..];
        Assert.DoesNotContain("/Info", trailer, StringComparison.Ordinal);
        var metadata = Metadata().Match(Encoding.UTF8.GetString(pdf)).Value;
        Assert.Equal("xmpmeta", XElement.Parse(metadata).Name.LocalName);
        // The same pages always make the same file.
        Assert.Equal(pdf, Pdf(document, _archive));
    }

    [Fact]
    public void Every_object_stands_where_the_table_says()
    {
        using var work = Scan(3);
        using var document = work.Open();
        var pdf = Pdf(document, _archive);
        // One byte, one character.
        var text = Encoding.Latin1.GetString(pdf);
        var table = int.Parse(End().Match(text).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.StartsWith("xref\n0 ", text[table..], StringComparison.Ordinal);
        var places = Place().Matches(text[table..]);
        Assert.NotEmpty(places);
        for (var i = 0; i < places.Count; i++)
        {
            var at = int.Parse(places[i].Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.StartsWith($"{i + 1} 0 obj\n", text[at..(at + 20)], StringComparison.Ordinal);
        }
        var streams = Content().Matches(text);
        // A picture and its place for each page, the metadata, the profile.
        Assert.Equal(3 * 2 + 2, streams.Count);
        foreach (Match stream in streams)
        {
            var end = stream.Index + stream.Length + int.Parse(stream.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.StartsWith("\nendstream\nendobj\n", text[end..], StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(0, "RGBk")]
    [InlineData(1, "BRkG")]
    [InlineData(2, "kBGR")]
    [InlineData(3, "GkRB")]
    public void A_turned_scan_is_turned_and_its_pixels_are_kept(int turns, string corners)
    {
        using var work = Scan(1);
        work.Turn(Set(1), turns);
        using var document = work.Open();
        var pdf = Pdf(document, _archive, out var result);
        Assert.Equal(0, result.PagesDrawn);
        var scan = Samples.Page(1);
        Assert.True(pdf.AsSpan().IndexOf(scan.AsSpan(scan.AsSpan().IndexOf(new byte[] { 0xFF, 0xDB }))) > 0);
        using var copy = Reopen(pdf);
        Assert.Equal(corners, Corners(copy));
        Assert.Equal(document.GetPageSize(0).Width, copy.GetPageSize(0).Width, 0.01);
        Assert.Equal(document.GetPageSize(0).Height, copy.GetPageSize(0).Height, 0.01);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void A_photo_is_seen_as_its_camera_was_held(int orientation)
    {
        using var work = Import($"exif-{orientation}.jpg");
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, _archive));
        Assert.InRange(Distance(document.Draw(0, 150), copy.Draw(0, 150)), 0, 4);
    }

    [Theory]
    [InlineData("progressive.jpg", "/DeviceRGB")]
    [InlineData("gray.png", "/DeviceGray")]
    [InlineData("cmyk.jpg", "/DeviceRGB")]
    [InlineData("transparent.png", "/DeviceRGB")]
    public void Any_picture_is_written_in_colors_the_file_explains(string name, string colors)
    {
        using var work = Import(name);
        using var document = work.Open();
        var pdf = Pdf(document, _archive);
        Assert.True(Contains(pdf, colors));
        Assert.False(Contains(pdf, "/DeviceCMYK"));
        Assert.False(Contains(pdf, "/SMask"));
        using var copy = Reopen(pdf);
        // These pictures are tiny, and all of sharp edges.
        Assert.InRange(Distance(document.Draw(0, 150), copy.Draw(0, 150)), 0, 8);
    }

    [Fact]
    public void A_cropped_page_holds_nothing_else()
    {
        using var work = Scan(1);
        work.Crop(Set(1), new CropBox(0, 0, 0.5, 0.5));
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, _archive));
        Assert.Equal(document.GetPageSize(0).Width, copy.GetPageSize(0).Width, 0.01);
        Assert.InRange(Distance(document.Draw(0, 100), copy.Draw(0, 100)), 0, 4);
    }

    [Theory]
    [InlineData("one-pixel.png")]
    [InlineData("very-long.png")]
    public void No_page_is_smaller_or_larger_than_allowed(string name)
    {
        using var work = Import(name);
        using var document = work.Open();
        var size = document.GetPageSize(0);
        Assert.False(size is { Width: >= 3 and <= 14_400, Height: >= 3 and <= 14_400 });
        var text = Encoding.Latin1.GetString(Pdf(document, _archive));
        var box = Box().Match(text);
        foreach (var side in (int[])[1, 2]) Assert.InRange(double.Parse(box.Groups[side].Value, CultureInfo.InvariantCulture), 3, 14_400);
    }

    [Fact]
    public void Can_be_stopped()
    {
        using var work = Photos(1);
        using var document = work.Open();
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => PdfExporter.Write(document, _archive, new MemoryStream(), stop.Token));
    }

    [Fact]
    public void A_page_of_a_pdf_is_drawn()
    {
        using var work = Import("text-standard.pdf");
        using var document = work.Open();
        var pdf = Pdf(document, _archive, out var result);
        // The page of another PDF could hold what is not allowed.
        Assert.Equal(document.PageCount, result.PagesDrawn);
        Assert.True(Contains(pdf, "/DeviceGray"));
        Assert.False(Contains(pdf, "/Font"));
        using var copy = Reopen(pdf);
        Assert.InRange(Distance(document.Draw(0, 300), copy.Draw(0, 300)), 0, 2);
    }

    [Fact]
    public void The_file_can_be_asked_to_be_light()
    {
        using var work = Photos(2);
        using var document = work.Open();
        var whole = Pdf(document, _archive);
        var maximum = whole.Length / 4;
        var light = Pdf(document, _archive with { MaximumBytes = maximum }, out var result);
        Assert.True(result.Fits);
        Assert.InRange(light.Length, 1, maximum);
        Assert.True(Contains(light, "/GTS_PDFA1"));
    }

    [Fact]
    public void Words_are_refused()
    {
        using var work = Scan(1);
        using var document = work.Open();
        Assert.Throws<ArgumentException>(() => Pdf(document, _archive with { Words = [[]] }));
    }

    [GeneratedRegex(@"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]")]
    private static partial Regex Box();

    [GeneratedRegex(@"<x:xmpmeta.*</x:xmpmeta>", RegexOptions.Singleline)]
    private static partial Regex Metadata();

    [GeneratedRegex(@"startxref\n(\d+)\n%%EOF\n$")]
    private static partial Regex End();

    [GeneratedRegex(@"(\d{10}) 00000 n\r\n")]
    private static partial Regex Place();

    [GeneratedRegex(@"/Length (\d+) >>\nstream\r\n")]
    private static partial Regex Content();
}
