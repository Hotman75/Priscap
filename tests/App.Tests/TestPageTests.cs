using System.Numerics;
using PrinterApp.App.Upkeep;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests;

public sealed class TestPageTests
{
    private static readonly PaperSize A4 = new("iso_a4_210x297mm", 210, 297), Photo = new("na_index-4x6_4x6in", 101.6, 152.4);

    public static TheoryData<bool, bool> Pages => new() { { false, true }, { true, true }, { false, false } };

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_ink_has_its_lines_inside_the_sheet(bool isSmall, bool hasColor)
    {
        var page = Draw(isSmall ? Photo : A4, hasColor);
        Assert.Equal(hasColor, Has(page, 0, 255, 255));
        Assert.Equal(hasColor, Has(page, 255, 0, 255));
        Assert.Equal(hasColor, Has(page, 255, 255, 0));
        if (!hasColor) Assert.Equal((191, 191, 191), At(page, page.Width / 2, 440));
        Assert.True(Has(page, 0, 0, 0));

        // Most printers cannot print the last millimeters.
        var margin = page.Width / (isSmall ? 20 : 15);
        for (var y = 0; y < page.Height; y++)
            for (var x = 0; x < page.Width; x++)
                if (x < margin || y < margin || x >= page.Width - margin || y >= page.Height - margin) Assert.Equal((255, 255, 255), At(page, x, y));
    }

    [Fact]
    public void Little_of_the_sheet_is_inked()
    {
        var page = Draw(A4, hasColor: true);
        var inked = 0;
        for (var y = 0; y < page.Height; y++)
            for (var x = 0; x < page.Width; x++)
                if (At(page, x, y) != (255, 255, 255)) inked++;
        Assert.InRange(inked / (double)(page.Width * page.Height), 0.01, 0.08);
    }

    private static PixelImage Draw(PaperSize paper, bool hasColor)
    {
        using var document = DocumentOpener.Open(new MemoryStream(TestPage.Make(paper, "KCMY", hasColor)));
        Assert.Equal(1, document.PageCount);
        var size = document.GetPageSize(0);
        const float scale = 2;
        var image = PixelImage.Create((int)(size.Width * scale), (int)(size.Height * scale), PixelFormat.Rgb24);
        image.Pixels.Span.Fill(255);
        document.DrawPage(0, image, Matrix3x2.CreateScale(scale), new(0, 0, image.Width, image.Height));
        return image;
    }

    private static bool Has(PixelImage page, int red, int green, int blue)
    {
        for (var y = 0; y < page.Height; y++)
            for (var x = 0; x < page.Width; x++)
                if (At(page, x, y) == (red, green, blue)) return true;
        return false;
    }

    private static (int, int, int) At(PixelImage page, int x, int y)
    {
        var line = page.Line(y);
        return (line[x * 3], line[x * 3 + 1], line[x * 3 + 2]);
    }
}
