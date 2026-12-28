using System.Numerics;
using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Images.Metadata;
using PrinterApp.Documents.Images.Resampling;
using PrinterApp.Documents.Opening;
using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.Documents.Images;

/// <summary>One page, of the size of the image. A drawing under way ends normally when it is closed.</summary>
internal sealed class ImageDocument : IOpenDocument
{
    private readonly Lock _gate = new();
    private readonly Stream _content;
    private readonly SKEncodedOrigin _origin;
    private readonly PageSize _size;
    private readonly WeakReference<RgbaImage> _image;
    private readonly (int Width, int Height) _stored;
    private bool _disposed;

    private ImageDocument(Stream content, SKEncodedOrigin origin, PageSize size, RgbaImage image) =>
        (_content, _origin, _size, _image, _stored) = (content, origin, size, new(image), (image.Width, image.Height));

    public int PageCount => 1;

    /// <summary>The pixels are decoded at once: a damaged file is told now, not on the way to the printer.</summary>
    public static ImageDocument Open(Stream content, FileKind kind, CancellationToken cancellation)
    {
        var resolution = ImageResolution.Read(content, kind);
        content.Position = 0;
        var source = new ImageSource(content);
        using var codec = ImageDecoder.Open(source);
        var stored = ImagePageSize.Of(codec.Info.Width, codec.Info.Height, resolution);
        if (Math.Max(stored.Width, stored.Height) > DocumentLimits.PageSide) throw new DocumentException(DocumentError.TooLarge);
        cancellation.ThrowIfCancellationRequested();
        var image = ImageDecoder.Decode(codec, source);
        cancellation.ThrowIfCancellationRequested();
        RecentImages.Use(image);
        var seen = ImageOrientation.SwapsSides(codec.EncodedOrigin) ? new PageSize(stored.Height, stored.Width) : stored;
        return new(content, codec.EncodedOrigin, seen, image);
    }

    public PageSize GetPageSize(int pageIndex)
    {
        CheckIndex(pageIndex);
        return _size;
    }

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        CheckIndex(pageIndex);
        cancellation.ThrowIfCancellationRequested();
        var matrix = Affine.From(toTarget);
        if (PageArea.Find(target, clip, matrix, _size.Width, _size.Height) is not { } area || matrix.Invert() is not { } toPage) return;
        var image = GetImage();
        cancellation.ThrowIfCancellationRequested();
        var (width, height) = ImageOrientation.SwapsSides(_origin) ? (image.Height, image.Width) : (image.Width, image.Height);
        var toStored = toPage
            .Then(Affine.Scale(width / _size.Width, height / _size.Height))
            .Then(ImageOrientation.ToStored(_origin, image.Width, image.Height));
        ImageRenderer.Draw(image, target, toStored, area, cancellation);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _content.Dispose();
            if (_image.TryGetTarget(out var image)) RecentImages.Forget(image);
        }
    }

    private RgbaImage GetImage()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_image.TryGetTarget(out var image))
            {
                image = DecodeAgain();
                _image.SetTarget(image);
            }
            RecentImages.Use(image);
            return image;
        }
    }

    private RgbaImage DecodeAgain()
    {
        try
        {
            _content.Position = 0;
            var source = new ImageSource(_content);
            using var codec = ImageDecoder.Open(source);
            var image = ImageDecoder.Decode(codec, source);
            // Another program replaced the file: it is not the picture that was shown.
            return codec.EncodedOrigin == _origin && (image.Width, image.Height) == _stored ? image : throw new DocumentException(DocumentError.Unreadable);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentException(DocumentError.Unreadable, e);
        }
    }

    private void CheckIndex(int index)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        ArgumentOutOfRangeException.ThrowIfNotEqual(index, 0);
    }
}
