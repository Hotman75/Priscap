using PrinterApp.App.Documents;
using PrinterApp.Documents;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace PrinterApp.WindowsShell.Photos;

/// <summary>Windows knows the photos of phones once its own extensions for them are there.</summary>
internal sealed class WindowsPictureConverter : IPictureConverter
{
    private const double Quality = 0.92;

    /// <summary>Phones do not know the size on paper: the usual density of a printed photo.</summary>
    private const double PhotoDpi = 300;

    /// <summary>What a page is: itself, or its small copy.</summary>
    private const int SubfileTag = 254;

    private const int OrientationTag = 274;

    private const int DensityTag = 282;

    /// <summary>The first of the orientations that lay a page on its side. All those after it do too.</summary>
    private const uint FirstOnItsSide = 5;

    /// <summary>What the pages of one file may take on the disk: many pages can share the same few bytes of it.</summary>
    private const long MostBytes = 4L * 1024 * 1024 * 1024;

    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);

    /// <summary>A large photo takes a lot of memory: one at a time.</summary>
    private readonly Lock _turn = new();

    public bool TryConvert(string photo, string jpeg) => Try(() => InTurn(() => ConvertAsync(photo, jpeg)));

    public bool TrySplit(string tiff, Func<Stream> newPage, CancellationToken cancellationToken) => Try(() => Split(tiff, newPage, cancellationToken));

    private static bool Try(Func<bool> work)
    {
        try
        {
            return work();
        }
        catch (OutOfMemoryException)
        {
            throw new DocumentException(DocumentError.TooLarge);
        }
        catch (Exception ex) when (ex.HResult is DiskFull or HandleDiskFull)
        {
            // Not the fault of the photo. Windows says it in its own way.
            throw new IOException("The disk is full.", ex.HResult);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or DocumentException))
        {
            // The extension is missing, or the photo is damaged: Windows answers the same in many ways.
            return false;
        }
    }

    private T InTurn<T>(Func<Task<T>> work)
    {
        lock (_turn) return work().GetAwaiter().GetResult();
    }

    private static async Task<bool> ConvertAsync(string photo, string jpeg)
    {
        await using var source = OpenToRead(photo);
        var decoder = await BitmapDecoder.CreateAsync(source.AsRandomAccessStream());
        CheckSize(decoder);
        var isOpaque = decoder.BitmapAlphaMode == BitmapAlphaMode.Ignore;
        using var picture = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, isOpaque ? BitmapAlphaMode.Ignore : BitmapAlphaMode.Premultiplied, Reduce(decoder, ScaleOf(decoder)),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);

        await using var target = new FileStream(jpeg, FileMode.Create, FileAccess.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, target.AsRandomAccessStream(),
            new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(Quality, PropertyType.Single) });
        if (isOpaque)
        {
            (picture.DpiX, picture.DpiY) = (PhotoDpi, PhotoDpi);
            encoder.SetSoftwareBitmap(picture);
        }
        else
        {
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)picture.PixelWidth, (uint)picture.PixelHeight, PhotoDpi, PhotoDpi, OnWhite(picture));
        }
        await encoder.FlushAsync();
        return true;
    }

    /// <summary>A JPEG has no transparency: what hides under it is often black, and would be printed.</summary>
    private static byte[] OnWhite(SoftwareBitmap picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyToBuffer(pixels.AsBuffer());
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var white = 255 - pixels[i + 3];
            for (var c = i; c < i + 3; c++) pixels[c] = (byte)Math.Min(255, pixels[c] + white);
        }
        return pixels;
    }

    private bool Split(string tiff, Func<Stream> newPage, CancellationToken cancellationToken)
    {
        using var source = OpenToRead(tiff);
        var decoder = BitmapDecoder.CreateAsync(source.AsRandomAccessStream()).AsTask(cancellationToken).GetAwaiter().GetResult();
        var isAnyPage = false;
        var written = 0L;
        for (uint i = 0; i < decoder.FrameCount; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The photos of a phone can come in between two pages.
            var size = InTurn(() => CopyPageAsync(decoder, i, newPage));
            if (size is null) continue;
            written += size.Value;
            if (written > MostBytes) throw new DocumentException(DocumentError.TooLarge);
            isAnyPage = true;
        }
        return isAnyPage;
    }

    /// <returns>What the page takes. Null when it is only the small copy of another.</returns>
    private static async Task<long?> CopyPageAsync(BitmapDecoder decoder, uint index, Func<Stream> newPage)
    {
        var frame = await decoder.GetFrameAsync(index);
        if ((await ReadTagAsync(frame, SubfileTag) & 1) == 1) return null;
        CheckSize(frame);
        var page = newPage();
        await WritePageAsync(frame, page);
        return page.Length;
    }

    /// <exception cref="DocumentException">Nobody can hold it: a file can claim any size.</exception>
    private static void CheckSize(IBitmapFrame frame)
    {
        if ((long)frame.PixelWidth * frame.PixelHeight > DocumentLimits.AnnouncedPixels) throw new DocumentException(DocumentError.TooLarge);
    }

    /// <summary>An A4 page at 1200 dpi is more than what is held in memory afterwards: it comes smaller, for the same size on paper.</summary>
    private static double ScaleOf(IBitmapFrame frame) =>
        Math.Min(1, Math.Sqrt((double)DocumentLimits.DecodedPixels / ((long)frame.PixelWidth * frame.PixelHeight)));

    private static BitmapTransform Reduce(IBitmapFrame frame, double scale) => scale == 1 ? new() : new()
    {
        ScaledWidth = Math.Max(1, (uint)(frame.PixelWidth * scale)),
        ScaledHeight = Math.Max(1, (uint)(frame.PixelHeight * scale)),
        InterpolationMode = BitmapInterpolationMode.Fant,
    };

    private static async Task WritePageAsync(BitmapFrame frame, Stream page)
    {
        var scale = ScaleOf(frame);
        var alpha = frame.BitmapAlphaMode == BitmapAlphaMode.Ignore ? BitmapAlphaMode.Ignore : BitmapAlphaMode.Straight;
        using var picture = await frame.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, alpha, Reduce(frame, scale),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        // Windows makes up a density when the file has none, which would give a page of the size of a poster.
        var (dpiX, dpiY) = await ReadTagAsync(frame, DensityTag) is null ? (PhotoDpi, PhotoDpi) : (frame.DpiX * scale, frame.DpiY * scale);
        // Turned on its side, the page keeps its own two densities: a fax has twice as many dots one way.
        var isTurned = await ReadTagAsync(frame, OrientationTag) >= FirstOnItsSide;
        (picture.DpiX, picture.DpiY) = isTurned ? (dpiY, dpiX) : (dpiX, dpiY);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, page.AsRandomAccessStream());
        encoder.SetSoftwareBitmap(picture);
        await encoder.FlushAsync();
    }

    /// <returns>Null when the file does not say. A fraction, which nobody reads here, is any other value.</returns>
    private static async Task<uint?> ReadTagAsync(BitmapFrame frame, int tag)
    {
        var name = $"/ifd/{{ushort={tag}}}";
        try
        {
            var read = await frame.BitmapProperties.GetPropertiesAsync([name]);
            if (!read.TryGetValue(name, out var found)) return null;
            return found.Value switch { uint value => value, ushort value => value, _ => 0 };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Others can still use the file meanwhile.</summary>
    private static FileStream OpenToRead(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
