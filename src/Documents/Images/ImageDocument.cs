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

    /// <summary>Smaller than the file says for a very large picture.</summary>
    private readonly (int Width, int Height) _decoded;

    /// <summary>In pixels per inch, across and down, of the picture as it is stored.</summary>
    private readonly (double X, double Y) _resolution;

    private readonly bool _isPlainJpeg;
    private readonly bool _isIncomplete;
    private bool _disposed;

    private ImageDocument(Stream content, SKEncodedOrigin origin, PageSize size, RgbaImage image, (double X, double Y) resolution, bool isPlainJpeg, bool isIncomplete) =>
        (_content, _origin, _size, _image, _decoded, _resolution, _isPlainJpeg, _isIncomplete) =
        (content, origin, size, new(image), (image.Width, image.Height), resolution, isPlainJpeg, isIncomplete);

    public int PageCount => 1;

    /// <summary>The pixels are stored as they are seen.</summary>
    public bool IsUpright => _origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default;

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
        var (image, isIncomplete) = ImageDecoder.Decode(codec, source);
        cancellation.ThrowIfCancellationRequested();
        RecentImages.Use(image);
        var seen = ImageOrientation.SwapsSides(codec.EncodedOrigin) ? new PageSize(stored.Height, stored.Width) : stored;
        // Without its color profile, any other picture would change its colors.
        var isPlainJpeg = !isIncomplete && kind == FileKind.Jpeg && codec.Info.ColorSpace is null or { IsSrgb: true };
        return new(content, codec.EncodedOrigin, seen, image, (codec.Info.Width / stored.Width * 72, codec.Info.Height / stored.Height * 72), isPlainJpeg, isIncomplete);
    }

    public PageSize GetPageSize(int pageIndex)
    {
        CheckIndex(pageIndex);
        return _size;
    }

    public double? GetResolution(int pageIndex)
    {
        CheckIndex(pageIndex);
        var (width, height) = ImageOrientation.SwapsSides(_origin) ? (_decoded.Height, _decoded.Width) : _decoded;
        return Math.Max(width / _size.Width, height / _size.Height) * 72;
    }

    public bool IsIncomplete(int pageIndex)
    {
        CheckIndex(pageIndex);
        return _isIncomplete;
    }

    public PageOrigin GetOrigin(int pageIndex)
    {
        CheckIndex(pageIndex);
        return new(this, pageIndex);
    }

    /// <summary>From the picture as it is stored to the picture as it is seen, both one unit wide and high.</summary>
    public Affine FromStored => ImageOrientation.ToStored(_origin, 1, 1).Invert()!.Value;

    /// <returns>Null when the pixels cannot be used as they are.</returns>
    public StoredJpeg? ReadJpeg()
    {
        if (!_isPlainJpeg) return null;
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_content.Length > Array.MaxLength) return null;
                var file = new byte[_content.Length];
                _content.Position = 0;
                _content.ReadExactly(file);
                return StoredJpeg.Read(file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentException(DocumentError.Unreadable, e);
        }
    }

    /// <summary>As a file of its own, of the same size on paper.</summary>
    public byte[]? ReadJpegFile() => ReadJpeg()?.WithResolution(_resolution.X, _resolution.Y);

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
            var (image, isIncomplete) = ImageDecoder.Decode(codec, source);
            // Another program replaced the file: it is not the picture that was shown.
            return isIncomplete == _isIncomplete && codec.EncodedOrigin == _origin && (image.Width, image.Height) == _decoded ? image : throw new DocumentException(DocumentError.Unreadable);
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
