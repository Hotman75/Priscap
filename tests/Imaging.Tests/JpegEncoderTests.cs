using System.Buffers.Binary;
using SkiaSharp;

namespace PrinterApp.Imaging.Tests;

/// <summary>What is in the file is read here from its bytes; the pixels are read by the library.</summary>
public sealed class JpegEncoderTests
{
    [Theory]
    [InlineData(PixelFormat.Gray8, 300)]
    [InlineData(PixelFormat.Rgb24, 600)]
    [InlineData(PixelFormat.Rgb24, 65535)]
    public void The_resolution_is_written_in_pixels_per_inch(PixelFormat format, int resolution)
    {
        var jpeg = Encode(PixelImage.Create(20, 10, format), new(resolution));
        Assert.Equal([0xFF, 0xD8, 0xFF, 0xE0, 0, 16, .. "JFIF\0"u8], jpeg[..11]);
        Assert.Equal(1, jpeg[13]); // pixels per inch
        Assert.Equal(resolution, BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(14)));
        Assert.Equal(resolution, BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(16)));
        Assert.Equal([0xFF, 0xD9], jpeg[^2..]);
    }

    [Theory]
    [InlineData(PixelFormat.Gray8, JpegContent.Text, "11")]
    [InlineData(PixelFormat.Gray8, JpegContent.Photo, "11")]
    [InlineData(PixelFormat.Rgb24, JpegContent.Text, "11 11 11")]
    [InlineData(PixelFormat.Rgb24, JpegContent.Photo, "22 11 11")]
    public void The_file_is_baseline_and_keeps_the_color_detail_of_text(PixelFormat format, JpegContent content, string sampling)
    {
        var jpeg = Encode(PixelImage.Create(33, 17, format), new(300, Content: content));
        var frame = Block(jpeg, 0xC0); // C0 is baseline
        Assert.Equal((17, 33), (BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(1)), BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(3))));
        Assert.Equal(sampling, string.Join(' ', Enumerable.Range(0, frame[5]).Select(c => frame[7 + 3 * c].ToString("X2", null))));
    }

    [Fact]
    public void No_color_profile_is_written() =>
        Assert.Throws<InvalidOperationException>(() => Block(Encode(PixelImage.Create(8, 8, PixelFormat.Rgb24), new(300)), 0xE2));

    [Fact]
    public void Colors_come_back_in_the_right_order_and_place()
    {
        var image = PixelImage.Create(48, 32, PixelFormat.Rgb24);
        (byte Red, byte Green, byte Blue)[] colors = [(200, 30, 60), (40, 180, 90), (20, 60, 220)];
        for (var i = 0; i < 48 * 32; i++)
        {
            var (red, green, blue) = colors[i % 48 / 16];
            new[] { red, green, blue }.CopyTo(image.Pixels.Span[(3 * i)..]);
        }
        foreach (var content in Enum.GetValues<JpegContent>())
        {
            using var decoded = SKBitmap.Decode(Encode(image, new(300, 95, content)));
            Assert.Equal((48, 32), (decoded.Width, decoded.Height));
            foreach (var (index, color) in colors.Index())
            {
                var pixel = decoded.GetPixel(8 + 16 * index, 20);
                Assert.InRange(pixel.Red, color.Red - 6, color.Red + 6);
                Assert.InRange(pixel.Green, color.Green - 6, color.Green + 6);
                Assert.InRange(pixel.Blue, color.Blue - 6, color.Blue + 6);
            }
        }
    }

    [Fact]
    public void Gray_comes_back_from_an_odd_width()
    {
        var image = PixelImage.Create(37, 21, PixelFormat.Gray8);
        for (var y = 0; y < 21; y++)
            for (var x = 0; x < 37; x++) image.Line(y)[x] = (byte)(5 * x + 2 * y);
        using var decoded = SKBitmap.Decode(Encode(image, new(300, 100)));
        for (var y = 0; y < 21; y++)
            for (var x = 0; x < 37; x++) Assert.InRange(decoded.GetPixel(x, y).Red, 5 * x + 2 * y - 3, 5 * x + 2 * y + 3);
    }

    [Fact]
    public void Quality_and_content_decide_the_size()
    {
        var image = PixelImage.Create(256, 256, PixelFormat.Rgb24);
        new Random(1).NextBytes(image.Pixels.Span);
        var best = Encode(image, new(300, 95)).Length;
        Assert.True(Encode(image, new(300, 50)).Length < best);
        Assert.True(Encode(image, new(300, 95, JpegContent.Photo)).Length < best);
    }

    [Fact]
    public void An_error_of_the_output_reaches_the_caller()
    {
        using var closed = new MemoryStream(new byte[4], writable: true);
        Assert.Throws<NotSupportedException>(() => JpegEncoder.Encode(PixelImage.Create(8, 8, PixelFormat.Gray8), new(300), closed));
    }

    [Fact]
    public void Impossible_requests_are_refused()
    {
        var image = PixelImage.Create(1, 1, PixelFormat.Gray8);
        foreach (var settings in new JpegSettings[] { new(0), new(65536), new(300, 0), new(300, 101), new(300, Content: (JpegContent)9) })
            Assert.Throws<ArgumentOutOfRangeException>(() => JpegEncoder.Encode(image, settings, Stream.Null));
        Encode(PixelImage.Create(JpegEncoder.MaximumSide, 1, PixelFormat.Gray8), new(300));
        Assert.Throws<ArgumentException>(() => Encode(PixelImage.Create(JpegEncoder.MaximumSide + 1, 1, PixelFormat.Gray8), new(300)));
    }

    private static byte[] Encode(PixelImage image, JpegSettings settings)
    {
        using var output = new MemoryStream();
        JpegEncoder.Encode(image, settings, output);
        return output.ToArray();
    }

    /// <summary>The content of the first block with this marker, before the compressed data.</summary>
    private static byte[] Block(byte[] jpeg, byte marker)
    {
        for (var position = 2; jpeg[position + 1] != 0xDA;)
        {
            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(position + 2));
            if (jpeg[position + 1] == marker) return jpeg[(position + 4)..(position + 2 + length)];
            position += 2 + length;
        }
        throw new InvalidOperationException($"There is no block {marker:X2}.");
    }
}
