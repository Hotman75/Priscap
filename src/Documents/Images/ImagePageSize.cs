using PrinterApp.Documents.Images.Metadata;

namespace PrinterApp.Documents.Images;

/// <summary>The size on paper of an image: the resolution of its file when it can be believed.</summary>
internal static class ImagePageSize
{
    /// <summary>The usual density of a printed photo, and what most cameras write.</summary>
    public const double DefaultDpi = 300;

    private const double MinimumDpi = 50;
    private const double MaximumDpi = 4800;

    /// <summary>Exif asks to write 72 when the resolution is unknown: it says nothing about the size.</summary>
    private const double UnknownDpi = 72;

    /// <summary>A fax has twice as many dots in one direction; beyond this ratio the values are wrong.</summary>
    private const double MaximumRatio = 5;

    /// <summary>Of the image as it is stored, before its orientation.</summary>
    public static PageSize Of(int width, int height, ImageResolution? announced)
    {
        var dpi = announced is { } r && IsCredible(r) ? r : new(DefaultDpi, DefaultDpi);
        return new(width * 72 / dpi.X, height * 72 / dpi.Y);
    }

    private static bool IsCredible(ImageResolution r) =>
        r.X is >= MinimumDpi and <= MaximumDpi && r.Y is >= MinimumDpi and <= MaximumDpi
        && r.X / r.Y is >= 1 / MaximumRatio and <= MaximumRatio
        && !(Math.Abs(r.X - UnknownDpi) < 0.1 && Math.Abs(r.Y - UnknownDpi) < 0.1);
}
