using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;
using SkiaSharp;

namespace PrinterApp.Printing.Tests;

/// <summary>What the printer receives, down to the pixel.</summary>
public sealed class PagesTests : PrintingTest
{
    private static readonly PrintSettings Gray = new() { Color = PrintColor.BlackAndWhite };

    [Theory]
    [InlineData("printer", PrintColor.Color)]
    [InlineData("printer", PrintColor.BlackAndWhite)]
    [InlineData("hp", PrintColor.Color)]
    [InlineData("hp", PrintColor.BlackInkOnly)]
    public async Task Pages_arrive_as_they_were_drawn(string device, PrintColor color)
    {
        using var document = new ColoredDocument(3);
        var recipe = await RecipeAsync(device, new() { Color = color });
        var outcome = await PrintAsync(device, document, recipe);

        Assert.Equal((PrintResult.Completed, 3), (outcome.Result, outcome.Printed));
        var pages = Assert.Single(Received(device)).ReadPages();
        Assert.Equal(3, pages.Count);
        for (var i = 0; i < 3; i++) Assert.True(pages[i].Pixels.Span.SequenceEqual(Drawn(document, recipe, i)), $"Page {i} differs.");
    }

    [Fact]
    public async Task Large_pages_are_drawn_in_bands_without_a_seam()
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", new() { Quality = PrintQuality.High });
        Assert.Equal(600, recipe.Resolution);
        await PrintAsync("printer", document, recipe);
        Assert.True(Assert.Single(Assert.Single(Received("printer")).ReadPages()).Pixels.Span.SequenceEqual(Drawn(document, recipe, 0)));
    }

    [Theory]
    [InlineData(PrintColor.Color, PrintQuality.Normal)]
    [InlineData(PrintColor.BlackAndWhite, PrintQuality.Normal)]
    [InlineData(PrintColor.Color, PrintQuality.High)]
    public async Task Backs_are_turned_the_way_the_printer_asks(PrintColor color, PrintQuality quality)
    {
        using var document = new ColoredDocument(2);
        var recipe = await RecipeAsync("hp", new() { Color = color, Quality = quality, Sides = Sides.TwoSidedLongEdge });
        Assert.Equal(SheetBack.Rotated, recipe.SheetBack);
        await PrintAsync("hp", document, recipe);

        var pages = Assert.Single(Received("hp")).ReadPages();
        Assert.True(pages[0].Pixels.Span.SequenceEqual(Drawn(document, recipe, 0)));
        Assert.True(pages[1].Pixels.Span.SequenceEqual(HalfTurn(Drawn(document, recipe, 1), color == PrintColor.Color ? 3 : 1)));
    }

    [Theory]
    [InlineData(PaperChoice.Plain, PrintColor.Color, true)]
    [InlineData(PaperChoice.Plain, PrintColor.BlackAndWhite, true)]
    [InlineData("photographic-glossy", PrintColor.Color, false)]
    [InlineData("photographic-glossy", PrintColor.BlackAndWhite, false)]
    public async Task Ink_is_saved_on_plain_paper_and_never_on_a_photo(string type, PrintColor color, bool isSaved)
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", new() { Color = color, Paper = PaperChoice.A4 with { Type = type }, InkSaving = InkSaving.Balanced });
        await PrintAsync("printer", document, recipe);
        var received = Assert.Single(Received("printer"));
        var format = color == PrintColor.Color ? PixelFormat.Rgb24 : PixelFormat.Gray8;
        var printed = received.Format == "image/jpeg" ? InkMeter.Measure(Decoded(received.Data)) : Ink(Assert.Single(received.ReadPages()).Pixels.ToArray(), format);
        var share = printed / Ink(Drawn(document, recipe, 0), format);
        if (isSaved) Assert.InRange(share, 0.2, 0.9);
        else Assert.Equal(1, share, 0.02);
    }

    [Theory]
    [InlineData("com.hp.brochure-glossy", true)]
    [InlineData("photographic-matte", true)]
    [InlineData("stationery-recycled", false)]
    public void Glossy_papers_of_a_maker_are_for_pictures(string type, bool expected) =>
        Assert.Equal(expected, (PaperChoice.A4 with { Type = type }).IsForPictures);

    [Fact]
    public async Task Photo_paper_is_printed_on_one_side_and_says_so()
    {
        var twoSided = new PrintSettings { Sides = Sides.TwoSidedLongEdge };
        var photo = await RecipeAsync("printer", twoSided with { Paper = PaperChoice.A4 with { Type = "photographic-glossy" } });
        Assert.Equal(Sides.OneSided, photo.Settings.Sides);
        Assert.Contains(PrintSetting.Sides, photo.Adapted);

        var plain = await RecipeAsync("printer", twoSided);
        Assert.Equal(Sides.TwoSidedLongEdge, plain.Settings.Sides);
        Assert.DoesNotContain(PrintSetting.Sides, plain.Adapted);
    }

    [Fact]
    public async Task Copies_of_an_odd_number_of_pages_start_on_a_new_sheet()
    {
        using var document = new ColoredDocument(3);
        var recipe = await RecipeAsync("printer", Gray with { Sides = Sides.TwoSidedLongEdge, Copies = 2 });
        await PrintAsync("printer", document, recipe);

        var received = Assert.Single(Received("printer"));
        Assert.False(received.Attributes.Contains("copies"));
        var pages = received.ReadPages();
        Assert.Equal(7, pages.Count);
        Assert.Equal(-1, pages[3].Pixels.Span.IndexOfAnyExcept((byte)255));
        Assert.True(pages[4].Pixels.Span.SequenceEqual(Drawn(document, recipe, 0)));
    }

    [Theory]
    [InlineData(true, new[] { 0, 1, 0, 1 })]
    [InlineData(false, new[] { 0, 0, 1, 1 })]
    public async Task Copies_come_out_in_the_chosen_order(bool collated, int[] expected)
    {
        using var document = new ColoredDocument(2);
        var recipe = await RecipeAsync("printer", Gray with { Copies = 2, Collated = collated });
        await PrintAsync("printer", document, recipe);
        var drawn = new[] { Drawn(document, recipe, 0), Drawn(document, recipe, 1) };
        var pages = Assert.Single(Received("printer")).ReadPages();
        Assert.Equal(expected, pages.Select(p => Array.FindIndex(drawn, d => p.Pixels.Span.SequenceEqual(d))));
    }

    [Fact]
    public async Task The_printer_makes_the_copies_of_a_single_sheet()
    {
        using var document = new ColoredDocument(1);
        var recipe = await RecipeAsync("printer", Gray with { Copies = 4 });
        var outcome = await PrintAsync("printer", document, recipe);
        Assert.Equal(4, outcome.Printed);
        var received = Assert.Single(Received("printer"));
        Assert.Equal(4, received.Attributes["copies"][0].AsInteger());
        Assert.Single(received.ReadPages());
    }

    [Fact]
    public async Task Jpeg_pages_go_one_by_one()
    {
        using var document = new ColoredDocument(2);
        var recipe = await RecipeAsync("hp", new() { Color = PrintColor.ColorInksOnly });
        var outcome = await PrintAsync("hp", document, recipe);
        Assert.Equal((PrintResult.Completed, 2), (outcome.Result, outcome.Printed));
        Assert.Equal(["image/jpeg", "image/jpeg"], Received("hp").Select(d => d.Format));
        for (var i = 0; i < 2; i++) AssertLooksLike(Drawn(document, recipe, i), Drawn(document, recipe, 1 - i), Received("hp")[i].Data);
        Assert.Equal((2, 2, 2, 2), Progress[^1] is var p ? (p.Sent, p.ToSend, p.Printed, p.ToPrint) : default);
    }

    [Fact]
    public async Task Pages_go_in_apple_raster_to_a_printer_that_knows_nothing_else()
    {
        using var document = new ColoredDocument(2);
        var recipe = await RecipeAsync("hp", new() { Color = PrintColor.BlackAndWhite, Sides = Sides.TwoSidedLongEdge }) with { Format = PrintFormat.AppleRaster };
        await PrintAsync("hp", document, recipe);
        var received = Assert.Single(Received("hp"));
        Assert.Equal("image/urf", received.Format);
        Assert.True(received.ReadPages()[1].Pixels.Span.SequenceEqual(HalfTurn(Drawn(document, recipe, 1), 1)));
    }

    /// <summary>JPEG changes the pixels a little: the page must be far closer to its own drawing than to the other one.</summary>
    private static void AssertLooksLike(byte[] expected, byte[] other, ReadOnlyMemory<byte> jpeg)
    {
        using var bitmap = SKBitmap.Decode(jpeg.ToArray());
        var channels = expected.Length / (bitmap.Width * bitmap.Height);
        Assert.Equal(expected.Length, bitmap.Width * bitmap.Height * channels);
        long own = 0, wrong = 0;
        for (var i = 0; i < bitmap.Width * bitmap.Height; i += 997)
        {
            // Red is enough for a gray page, and for the colours of this document.
            var red = bitmap.GetPixel(i % bitmap.Width, i / bitmap.Width).Red;
            own += Math.Abs(red - expected[i * channels]);
            wrong += Math.Abs(red - other[i * channels]);
        }
        Assert.True(own * 4 < wrong, $"{own} against {wrong}");
    }

    private static double Ink(byte[] pixels, PixelFormat format) =>
        InkMeter.Measure(new(1, pixels.Length / (format == PixelFormat.Rgb24 ? 3 : 1), format, pixels));

    private static PixelImage Decoded(ReadOnlyMemory<byte> jpeg)
    {
        using var bitmap = SKBitmap.Decode(jpeg.ToArray());
        var image = PixelImage.Create(bitmap.Width, bitmap.Height, PixelFormat.Rgb24);
        foreach (var (i, color) in bitmap.Pixels.Index()) (new[] { color.Red, color.Green, color.Blue }).CopyTo(image.Pixels.Span[(3 * i)..]);
        return image;
    }

    private static byte[] HalfTurn(byte[] pixels, int bytesPerPixel) => [.. pixels.Chunk(bytesPerPixel).Reverse().SelectMany(p => p)];
}
