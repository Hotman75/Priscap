using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.App.Phone;

/// <summary>What is learned of a file by opening it once.</summary>
/// <param name="Pages">Zero when a password is needed to know.</param>
/// <param name="Picture">A small JPEG of a photo. Null for a PDF.</param>
internal sealed record ReceivedDocument(int Pages, byte[]? Picture)
{
    /// <summary>Twice as large as it shows, for the finest screens.</summary>
    private const double PictureSide = 128;
    private const int JpegQuality = 85;

    /// <exception cref="DocumentException">The app cannot open it.</exception>
    public static ReceivedDocument Read(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var document = DocumentOpener.Open(path, null, cancellationToken);
            return new(document.PageCount, IsPdf(path) ? null : Draw(document, cancellationToken));
        }
        catch (DocumentException ex) when (ex.Error == DocumentError.PasswordRequired)
        {
            return new(0, null);
        }
    }

    private static bool IsPdf(string path) => Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    private static byte[] Draw(IOpenDocument document, CancellationToken cancellationToken)
    {
        var size = document.GetPageSize(0);
        var scale = PictureSide / Math.Max(size.Width, size.Height);
        var image = PixelImage.Create(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale)), PixelFormat.Rgb24);
        image.Pixels.Span.Fill(byte.MaxValue);
        document.DrawPage(0, image, Matrix3x2.CreateScale((float)scale), new(0, 0, image.Width, image.Height), cancellationToken);
        using var picture = new MemoryStream();
        JpegEncoder.Encode(image, new(72, JpegQuality), picture);
        return picture.ToArray();
    }
}
