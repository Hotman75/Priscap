using PrinterApp.Documents.Tests.Making;
using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

public sealed class ImageSizeTests
{
    [Theory]
    [InlineData("exif-1.jpg", 64 * 72 / 96.0, 48 * 72 / 96.0)]
    [InlineData("exif-6.jpg", 64 * 72 / 96.0, 48 * 72 / 96.0)]
    [InlineData("gray.png", 64 * 72 / 96.0, 32 * 72 / 96.0)]
    [InlineData("200-dpi.bmp", 30 * 72 / 200.0, 20 * 72 / 200.0)]
    [InlineData("one-pixel.png", 72 / 300.0, 72 / 300.0)]
    [InlineData("transparent.webp", 64 * 72 / 300.0, 32 * 72 / 300.0)]
    public void The_size_comes_from_the_resolution_of_the_file_or_from_300_dpi(string file, double width, double height)
    {
        using var document = Fixture.Open(file);
        var size = document.GetPageSize(0);
        // PNG and BMP count the dots in a meter, without decimals.
        Assert.Equal(width, size.Width, width * 0.001);
        Assert.Equal(height, size.Height, height * 0.001);
    }

    [Theory]
    [InlineData(72, 300)]
    [InlineData(1, 300)]
    [InlineData(20_000, 300)]
    [InlineData(150, 150)]
    [InlineData(600, 600)]
    public void A_resolution_is_used_only_when_it_can_be_believed(int announced, int used)
    {
        using var document = Fixture.Open(PngFile.Write(600, 300, 8, PngFile.Gray, _ => new byte[600], dpi: announced));
        Assert.Equal(600 * 72.0 / used, document.GetPageSize(0).Width, 0.1);
    }
}
