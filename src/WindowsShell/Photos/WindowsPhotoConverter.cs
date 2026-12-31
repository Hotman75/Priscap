using PrinterApp.App.Phone;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace PrinterApp.WindowsShell.Photos;

/// <summary>Reads with Windows, which knows the photos of phones once its own extensions for them are there.</summary>
internal sealed class WindowsPhotoConverter : IPhotoConverter
{
    private const double Quality = 0.92;

    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);

    /// <summary>Far above any phone: a file can claim any size.</summary>
    private const long MostPixels = 250_000_000;

    /// <summary>A large photo takes a lot of memory: one at a time.</summary>
    private readonly Lock _turn = new();

    public bool TryConvert(string photo, string jpeg)
    {
        try
        {
            lock (_turn) return ConvertAsync(photo, jpeg).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex.HResult is DiskFull or HandleDiskFull)
        {
            // Not the fault of the photo. Windows says it in its own way.
            throw new IOException("The disk is full.", ex.HResult);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The extension is missing, or the photo is damaged: Windows answers the same in many ways.
            return false;
        }
    }

    private static async Task<bool> ConvertAsync(string photo, string jpeg)
    {
        await using var source = File.OpenRead(photo);
        var decoder = await BitmapDecoder.CreateAsync(source.AsRandomAccessStream());
        if ((long)decoder.PixelWidth * decoder.PixelHeight > MostPixels) return false;
        using var picture = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);

        await using var target = new FileStream(jpeg, FileMode.Create, FileAccess.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, target.AsRandomAccessStream(),
            new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(Quality, PropertyType.Single) });
        encoder.SetSoftwareBitmap(picture);
        await encoder.FlushAsync();
        return true;
    }
}
