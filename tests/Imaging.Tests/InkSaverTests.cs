using PrinterApp.Imaging.Ink;

namespace PrinterApp.Imaging.Tests;

/// <summary>Drawings at the resolution of the map: 144 pixels per inch, so 15 pixels are 2.6 mm.</summary>
public sealed class InkSaverTests
{
    [Theory]
    [InlineData(InkSaving.Balanced)]
    [InlineData(InkSaving.Strong)]
    public void Text_and_lines_keep_all_their_ink(InkSaving saving)
    {
        var page = Paper();
        for (var x = 10; x < 180; x += 9) Fill(page, x, 20, 5, 12, 0);
        Fill(page, 10, 60, 180, 3, 0);
        Fill(page, 10, 80, 180, 10, 90);
        var before = page.Pixels.ToArray();
        Save(page, saving);
        Assert.Equal(before, page.Pixels.ToArray());
    }

    [Fact]
    public void A_solid_is_lightened_up_to_its_edges_and_the_paper_stays_white()
    {
        var page = Paper();
        Fill(page, 50, 50, 80, 60, 0);
        Save(page, InkSaving.Balanced);
        for (var y = 0; y < 200; y++)
        {
            for (var x = 0; x < 200; x++)
            {
                var isInside = x is >= 50 and < 130 && y is >= 50 and < 110;
                Assert.Equal(isInside ? 89 : 255, page.Line(y)[x]);
            }
        }
    }

    [Fact]
    public void Strong_saves_more_than_balanced()
    {
        var (balanced, strong) = (Paper(), Paper());
        foreach (var page in new[] { balanced, strong }) Fill(page, 50, 50, 80, 60, 40);
        Save(balanced, InkSaving.Balanced);
        Save(strong, InkSaving.Strong);
        Assert.InRange(InkMeter.Measure(strong), 0, InkMeter.Measure(balanced) - 0.01);
    }

    [Fact]
    public void White_letters_on_a_dark_background_stay_white_with_no_dark_patch_between_them()
    {
        var page = Paper();
        Fill(page, 10, 50, 180, 60, 0);
        // Gaps of 4 pixels: far too thin to be solids of their own.
        for (var x = 40; x < 150; x += 9) Fill(page, x, 65, 5, 25, 255);
        Save(page, InkSaving.Balanced);
        Assert.Equal(255, page.Line(75)[42]);
        Assert.Equal(89, page.Line(75)[47]);
        Assert.Equal(89, page.Line(75)[20]);
    }

    [Fact]
    public void The_inside_of_a_white_letter_is_lightened_like_the_background()
    {
        var page = Paper();
        Fill(page, 10, 50, 180, 60, 0);
        Fill(page, 60, 65, 20, 25, 255);
        Fill(page, 65, 70, 10, 15, 0);
        Save(page, InkSaving.Balanced);
        Assert.Equal(89, page.Line(77)[70]);
        Assert.Equal(255, page.Line(77)[62]);
    }

    [Fact]
    public void Black_text_in_a_white_cell_of_a_dark_table_stays_black()
    {
        var page = Paper();
        Fill(page, 10, 30, 180, 140, 0);
        Fill(page, 30, 80, 140, 28, 255);
        for (var x = 36; x < 100; x += 9) Fill(page, x, 88, 5, 12, 0);
        Save(page, InkSaving.Balanced);
        Assert.Equal(0, page.Line(94)[38]);
        Assert.Equal(89, page.Line(50)[38]);
    }

    [Fact]
    public void Black_text_on_a_gray_background_stays_black()
    {
        var page = Paper();
        Fill(page, 10, 50, 180, 60, 190);
        Fill(page, 60, 70, 5, 20, 0);
        Save(page, InkSaving.Strong);
        Assert.Equal(0, page.Line(80)[62]);
        Assert.InRange(page.Line(80)[30], (byte)220, (byte)240);
    }

    [Theory]
    [InlineData(255, 255, 0)]
    [InlineData(0, 255, 255)]
    [InlineData(255, 0, 0)]
    [InlineData(255, 192, 0)]
    public void Black_text_on_a_bright_color_stays_black(byte red, byte green, byte blue)
    {
        foreach (var saving in new[] { InkSaving.Balanced, InkSaving.Strong })
        {
            var page = PixelImage.Create(200, 200, PixelFormat.Rgb24);
            page.Pixels.Span.Fill(255);
            for (var y = 50; y < 110; y++)
            {
                for (var x = 10; x < 190; x++) new[] { red, green, blue }.CopyTo(page.Line(y)[(3 * x)..]);
            }
            for (var y = 70; y < 90; y++) page.Line(y).Slice(3 * 60, 3 * 5).Clear();
            Save(page, saving);
            Assert.InRange(page.Line(80)[3 * 62], (byte)0, (byte)3);
            var background = page.Line(80).Slice(3 * 30, 3).ToArray();
            Assert.True(background.Min() > 60, $"{background[0]} {background[1]} {background[2]}");
        }
    }

    [Fact]
    public void A_pale_tint_does_not_vanish()
    {
        var page = PixelImage.Create(200, 200, PixelFormat.Rgb24);
        for (var i = 0; i < 200 * 200; i++) new byte[] { 255, 255, 200 }.CopyTo(page.Pixels.Span[(3 * i)..]);
        Save(page, InkSaving.Balanced);
        Assert.InRange(page.Line(9)[29], (byte)200, (byte)238);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void The_lines_of_a_table_stay_black_even_when_they_touch_its_dark_header(int thickness)
    {
        var page = Paper();
        Fill(page, 10, 10, 180, 30, 0);
        for (var x = 10; x < 190; x += 40) Fill(page, x, 40, thickness, 140, 0);
        for (var y = 60; y < 180; y += 30) Fill(page, 10, y, 180, thickness, 0);
        Save(page, InkSaving.Strong);
        Assert.Equal(0, page.Line(50)[50]);
        Assert.Equal(0, page.Line(120)[100]);
        Assert.InRange(page.Line(25)[100], (byte)150, (byte)156);
    }

    [Fact]
    public void A_bar_along_the_edge_of_the_sheet_is_a_line_and_a_band_there_is_a_solid()
    {
        var page = Paper();
        Fill(page, 0, 0, 8, 200, 0);
        Fill(page, 160, 0, 40, 200, 0);
        Save(page, InkSaving.Balanced);
        Assert.Equal(0, page.Line(100)[4]);
        Assert.Equal(89, page.Line(100)[199]);
        Assert.Equal(89, page.Line(0)[180]);
    }

    [Theory]
    [InlineData(8, 3)]
    [InlineData(15, 4)]
    [InlineData(80, 4)]
    public void The_grain_of_a_dark_picture_is_not_made_stronger(int tone, double grain)
    {
        var page = Paper();
#pragma warning disable CA5394 // Only a varied picture, the same at each run.
        var random = new Random(7);
        foreach (ref var value in page.Pixels.Span)
        {
            var normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
            value = (byte)Math.Clamp(tone + grain * normal, 0, 255);
        }
#pragma warning restore CA5394
        var before = Deviation(page);
        Save(page, InkSaving.Balanced);
        Assert.InRange(Deviation(page), 0, before * 1.25);
        Assert.InRange(page.Pixels.ToArray().Average(value => value), tone + 50, 255);

        static double Deviation(PixelImage image)
        {
            var values = image.Pixels.ToArray();
            var mean = values.Average(value => value);
            return Math.Sqrt(values.Average(value => (value - mean) * (value - mean)));
        }
    }

    [Fact]
    public void The_gray_of_a_scanned_paper_disappears()
    {
        var page = Paper();
        page.Pixels.Span.Fill(247);
        Fill(page, 60, 70, 5, 20, 0);
        Save(page, InkSaving.Balanced);
        Assert.Equal(255, page.Line(10)[10]);
        Assert.Equal(0, page.Line(80)[62]);
    }

    [Fact]
    public void Colors_keep_their_hue()
    {
        var page = PixelImage.Create(200, 200, PixelFormat.Rgb24);
        for (var i = 0; i < 200 * 200; i++) new byte[] { 0, 100, 200 }.CopyTo(page.Pixels.Span[(3 * i)..]);
        Save(page, InkSaving.Balanced);
        var (red, green, blue) = (255 - page.Line(9)[27], 255 - page.Line(9)[28], 255 - page.Line(9)[29]);
        Assert.InRange(red, 160, 170);
        Assert.InRange(green / (double)red, 0.59, 0.63);
        Assert.InRange(blue / (double)red, 0.20, 0.23);
    }

    [Theory]
    [InlineData(255, 0)]
    [InlineData(0, 1)]
    public void The_meter_goes_from_paper_to_a_full_black(int value, double expected)
    {
        foreach (var format in Enum.GetValues<PixelFormat>())
        {
            var page = PixelImage.Create(10, 10, format);
            page.Pixels.Span.Fill((byte)value);
            Assert.Equal(expected, InkMeter.Measure(page), 6);
        }
    }

    private static PixelImage Paper()
    {
        var page = PixelImage.Create(200, 200, PixelFormat.Gray8);
        page.Pixels.Span.Fill(255);
        return page;
    }

    private static void Fill(PixelImage page, int left, int top, int width, int height, byte value)
    {
        for (var y = top; y < top + height; y++) page.Line(y).Slice(left, width).Fill(value);
    }

    private static void Save(PixelImage page, InkSaving saving) =>
        new InkSaver(SolidMap.From(page, TestContext.Current.CancellationToken), saving).Apply(page, SolidMap.DotsPerInch, 0);
}
