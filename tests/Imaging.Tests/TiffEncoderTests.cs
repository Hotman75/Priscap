using System.Buffers.Binary;
using System.IO.Compression;

namespace PrinterApp.Imaging.Tests;

public sealed class TiffEncoderTests
{
    [Fact]
    public void Gives_back_each_page_to_the_pixel()
    {
        // The second one takes several strips, and the last strip is shorter.
        PixelImage[] pages = [Noise(7, 5, PixelFormat.Gray8), Noise(1001, 703, PixelFormat.Rgb24), Noise(3, 1, PixelFormat.Rgb24)];

        var file = Write(pages);

        var read = Read(file);
        Assert.Equal(pages.Length, read.Count);
        for (var i = 0; i < pages.Length; i++)
        {
            Assert.Equal((pages[i].Width, pages[i].Height, pages[i].BytesPerPixel), (read[i].Width, read[i].Height, read[i].Samples));
            Assert.Equal(299.72, read[i].Resolution, 0.0001);
            Assert.True(pages[i].Pixels.Span.SequenceEqual(read[i].Pixels));
        }
    }

    [Fact]
    public void Starts_every_block_on_an_even_byte()
    {
        var read = Read(Write([.. Enumerable.Range(1, 9).Select(i => Noise(i, 3, PixelFormat.Gray8))]));
        Assert.All(read, page => Assert.True(page.Starts.All(start => start % 2 == 0)));
    }

    [Fact]
    public void Refuses_a_page_too_many()
    {
        var file = new TiffEncoder(new MemoryStream(), 1);
        file.Add(Noise(2, 2, PixelFormat.Gray8), 300, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => file.Add(Noise(2, 2, PixelFormat.Gray8), 300, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Refuses_a_file_too_large_before_writing_the_page()
    {
        var page = Noise(40, 40, PixelFormat.Gray8);
        var output = new MemoryStream();
        var file = new TiffEncoder(output, 2) { LargestFile = Write([page]).Length + 100 };
        file.Add(page, 299.72, TestContext.Current.CancellationToken);
        var written = output.Length;
        Assert.Throws<TiffTooLargeException>(() => file.Add(page, 299.72, TestContext.Current.CancellationToken));
        Assert.Equal(written, output.Length);
    }

    private static byte[] Write(PixelImage[] pages)
    {
        var output = new MemoryStream();
        var file = new TiffEncoder(output, pages.Length);
        foreach (var page in pages) file.Add(page, 299.72, TestContext.Current.CancellationToken);
        return output.ToArray();
    }

    private static PixelImage Noise(int width, int height, PixelFormat format)
    {
        var image = PixelImage.Create(width, height, format);
        new Random(width).NextBytes(image.Pixels.Span);
        return image;
    }

    private sealed record Page(int Width, int Height, int Samples, double Resolution, byte[] Pixels, List<int> Starts);

    private static List<Page> Read(byte[] file)
    {
        List<Page> pages = [];
        for (var directory = Int(4); directory != 0;)
        {
            var count = Short(directory);
            Dictionary<int, int[]> tags = [];
            var previous = 0;
            for (var i = 0; i < count; i++)
            {
                var at = directory + 2 + i * 12;
                var (tag, type, values) = (Short(at), Short(at + 2), Int(at + 4));
                Assert.True(tag > previous);
                previous = tag;
                var size = type == 3 ? 2 : 4;
                if (type == 5) values *= 2;
                var place = values * size <= 4 ? at + 8 : Int(at + 8);
                tags[tag] = [.. Enumerable.Range(0, values).Select(v => type == 3 ? Short(place + v * 2) : Int(place + v * 4))];
            }
            pages.Add(Decode(tags, directory));
            directory = Int(directory + 2 + count * 12);
        }
        return pages;

        Page Decode(Dictionary<int, int[]> tags, int directory)
        {
            var (width, height, samples) = (tags[256][0], tags[257][0], tags[277][0]);
            Assert.All(tags[258], bits => Assert.Equal(8, bits));
            Assert.Equal((8, 2, samples == 1 ? 1 : 2), (tags[259][0], tags[317][0], tags[262][0]));
            var pixels = new MemoryStream();
            for (var i = 0; i < tags[273].Length; i++)
            {
                using var strip = new ZLibStream(new MemoryStream(file, tags[273][i], tags[279][i]), CompressionMode.Decompress);
                var before = pixels.Length;
                strip.CopyTo(pixels);
                Assert.Equal(Math.Min(tags[278][0], height - i * tags[278][0]) * width * samples, pixels.Length - before);
            }
            var bytes = pixels.ToArray();
            for (var i = 0; i < bytes.Length; i++)
                if (i % (width * samples) >= samples) bytes[i] += bytes[i - samples];
            return new(width, height, samples, tags[282][0] / (double)tags[282][1], bytes, [directory, .. tags[273]]);
        }

        int Short(int at) => BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));
        int Int(int at) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));
    }
}
