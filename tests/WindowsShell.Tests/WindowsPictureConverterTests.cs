using PrinterApp.Documents;
using PrinterApp.Tests;
using PrinterApp.WindowsShell.Photos;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace PrinterApp.WindowsShell.Tests;

public sealed class WindowsPictureConverterTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly WindowsPictureConverter _converter = new();
    private readonly List<MemoryStream> _pages = [];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_page_keeps_its_size_on_paper()
    {
        Assert.True(Split(await TiffAsync(new(200, 100, 200, 200), new(204, 98, 204, 98))));
        Assert.Equal([(72, 36), (72, 72)], Sizes());
    }

    [Fact]
    public async Task A_page_on_its_side_is_turned_with_its_two_densities()
    {
        Assert.True(Split(await TiffAsync(new Frame(400, 100, 200, 100) { Orientation = 6 })));
        Assert.Equal([(72, 144)], Sizes());
    }

    [Fact]
    public async Task The_small_copy_of_a_page_is_not_a_page()
    {
        Assert.True(Split(await TiffAsync(new(200, 100, 200, 200), new Frame(20, 10, 20, 20) { IsSmallCopy = true })));
        Assert.Single(_pages);
    }

    [Fact]
    public async Task What_is_transparent_stays_so()
    {
        Assert.True(Split(await TiffAsync(new Frame(4, 4, 96, 96) { Alpha = 0 })));
        _pages[0].Position = 0;
        var decoder = await BitmapDecoder.CreateAsync(_pages[0].AsRandomAccessStream());
        var pixels = (await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)).DetachPixelData();
        Assert.Equal(0, pixels[3]);
    }

    [Fact]
    public async Task A_damaged_file_is_not_read()
    {
        var path = await TiffAsync(new Frame(200, 100, 200, 200));
        await File.WriteAllBytesAsync(path, (await File.ReadAllBytesAsync(path, Cancel))[..40], Cancel);
        Assert.False(Split(path));
    }

    [Fact]
    public async Task Whoever_gives_up_is_heard()
    {
        var path = await TiffAsync(new Frame(200, 100, 200, 200));
        Assert.ThrowsAny<OperationCanceledException>(() => _converter.TrySplit(path, NewPage, new(true)));
    }

    [Fact]
    public async Task A_photo_has_the_density_of_a_print()
    {
        // Windows reads any picture there: the photos of phones need an extension that not every computer has.
        var jpeg = Path.Combine(_folder.Root, "photo.jpg");
        Assert.True(_converter.TryConvert(await TiffAsync(new Frame(600, 300, 96, 96)), jpeg));
        using var document = DocumentOpener.Open(jpeg, cancellation: Cancel);
        Assert.Equal((144, 72), Rounded(document));
    }

    [Fact]
    public async Task A_photo_larger_than_what_is_held_in_memory_comes_smaller()
    {
        const int width = 12_000, height = 9_000;
        var large = Path.Combine(_folder.Root, "large.bmp");
        await File.WriteAllBytesAsync(large, OneBitBitmap(width, height), Cancel);
        var jpeg = Path.Combine(_folder.Root, "large.jpg");
        Assert.True(_converter.TryConvert(large, jpeg));
        await using var file = File.OpenRead(jpeg);
        var picture = await BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
        Assert.InRange((long)picture.PixelWidth * picture.PixelHeight, DocumentLimits.DecodedPixels * 9 / 10, DocumentLimits.DecodedPixels);
        Assert.Equal((double)width / height, (double)picture.PixelWidth / picture.PixelHeight, 0.01);
    }

    [Fact]
    public async Task What_is_transparent_in_a_photo_is_white_and_not_the_black_under_it()
    {
        var jpeg = Path.Combine(_folder.Root, "logo.jpg");
        Assert.True(_converter.TryConvert(await TiffAsync(new Frame(16, 16, 96, 96) { Alpha = 0 }), jpeg));
        await using var file = File.OpenRead(jpeg);
        var decoder = await BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
        Assert.All((await decoder.GetPixelDataAsync()).DetachPixelData(), v => Assert.InRange(v, 250, 255));
    }

    [Fact]
    public async Task A_square_page_on_its_side_is_turned_with_its_two_densities()
    {
        Assert.True(Split(await TiffAsync(new Frame(200, 200, 200, 100) { Orientation = 6 })));
        Assert.Equal([(144, 72)], Sizes());
    }

    [Fact]
    public void A_page_that_does_not_say_its_size_has_the_density_of_a_print()
    {
        Assert.True(Split(Bilevel(600, 300, null)));
        Assert.Equal([(144, 72)], Sizes());
    }

    [Fact]
    public void A_page_with_too_many_dots_keeps_its_size_on_paper()
    {
        Assert.True(Split(Bilevel(12_000, 9_600, 1200)));
        Assert.Equal([(720, 576)], Sizes());
    }

    [Fact]
    public void A_page_that_claims_any_size_is_too_large()
    {
        var path = Bilevel(40_000, 40_000, 1200);
        Assert.Equal(DocumentError.TooLarge, Assert.Throws<DocumentException>(() => Split(path)).Error);
        Assert.Empty(_pages);
    }

    public void Dispose()
    {
        _pages.ForEach(p => p.Dispose());
        _folder.Dispose();
    }

    private bool Split(string path) => _converter.TrySplit(path, NewPage, Cancel);

    private MemoryStream NewPage()
    {
        _pages.Add(new());
        return _pages[^1];
    }

    private List<(int, int)> Sizes() => _pages.ConvertAll(p =>
    {
        using var document = DocumentOpener.Open(new MemoryStream(p.ToArray()), cancellation: Cancel);
        return Rounded(document);
    });

    private static (int, int) Rounded(IOpenDocument document)
    {
        var size = document.GetPageSize(0);
        return ((int)Math.Round(size.Width), (int)Math.Round(size.Height));
    }

    private async Task<string> TiffAsync(params Frame[] frames)
    {
        var path = Path.Combine(_folder.Root, $"{Guid.NewGuid():N}.tif");
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.TiffEncoderId, file.AsRandomAccessStream());
        for (var i = 0; i < frames.Length; i++)
        {
            var frame = frames[i];
            if (i > 0) await encoder.GoToNextFrameAsync();
            var pixels = new byte[frame.Width * frame.Height * 4];
            for (var p = 3; p < pixels.Length; p += 4) pixels[p] = frame.Alpha;
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, (uint)frame.Width, (uint)frame.Height, frame.DpiX, frame.DpiY, pixels);
            var properties = new BitmapPropertySet();
            if (frame.Orientation != 1) properties["/ifd/{ushort=274}"] = new(frame.Orientation, PropertyType.UInt16);
            if (properties.Count > 0) await encoder.BitmapProperties.SetPropertiesAsync(properties);
        }
        await encoder.FlushAsync();
        MarkSmallCopies(file, frames);
        return path;
    }

    /// <summary>One black page of one bit per dot, that Windows would not write without a density.</summary>
    private string Bilevel(int width, int height, int? dpi)
    {
        var path = Path.Combine(_folder.Root, $"{Guid.NewGuid():N}.tif");
        using var writer = new BinaryWriter(File.Create(path));
        var size = (width + 7) / 8 * height;
        List<(ushort Tag, ushort Type, int Value)> tags =
            [(256, 4, width), (257, 4, height), (258, 3, 1), (259, 3, 1), (262, 3, 1), (273, 4, 16), (277, 3, 1), (278, 4, height), (279, 4, size)];
        if (dpi is not null) tags.AddRange([(282, 5, 8), (283, 5, 8), (296, 3, 2)]);
        writer.Write("II*\0"u8);
        writer.Write(16 + size);
        writer.Write(dpi ?? 0);
        writer.Write(1);
        writer.Write(new byte[size]);
        writer.Write((ushort)tags.Count);
        foreach (var (tag, type, value) in tags)
        {
            writer.Write(tag);
            writer.Write(type);
            writer.Write(1);
            writer.Write(value);
        }
        writer.Write(0);
        return path;
    }

    /// <summary>Windows reads this tag but always writes zero there.</summary>
    private static void MarkSmallCopies(FileStream file, Frame[] frames)
    {
        using var reader = new BinaryReader(file, System.Text.Encoding.ASCII, leaveOpen: true);
        file.Position = 4;
        foreach (var frame in frames)
        {
            file.Position = reader.ReadUInt32();
            for (int left = reader.ReadUInt16(); left > 0; left--)
            {
                var tag = reader.ReadUInt16();
                file.Position += 6;
                if (tag == 254 && frame.IsSmallCopy) file.Write([1, 0, 0, 0]);
                else file.Position += 4;
            }
        }
    }

    /// <summary>Many pixels in a small file.</summary>
    private static byte[] OneBitBitmap(int width, int height)
    {
        const int start = 62;
        var stride = (width + 31) / 32 * 4;
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write("BM"u8);
        writer.Write(start + stride * height);
        writer.Write(0);
        writer.Write(start);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)1);
        for (var i = 0; i < 6; i++) writer.Write(0);
        writer.Write(0x00000000);
        writer.Write(0x00ffffff);
        writer.Write(new byte[stride * height]);
        return file.ToArray();
    }

    private sealed record Frame(int Width, int Height, double DpiX, double DpiY)
    {
        public ushort Orientation { get; init; } = 1;

        public bool IsSmallCopy { get; init; }

        public byte Alpha { get; init; } = 255;
    }
}
