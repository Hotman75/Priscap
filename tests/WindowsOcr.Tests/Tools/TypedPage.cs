using System.Globalization;
using System.Numerics;
using System.Text;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.WindowsOcr.Tests.Tools;

/// <summary>An A4 page of typed text, as a scanner would see it.</summary>
internal static class TypedPage
{
    public const double Width = 595, Height = 842, Left = 60, FirstLine = 80, Spacing = 20, FontSize = 11;

    /// <param name="degrees">How much the sheet leans, clockwise.</param>
    public static PixelImage Draw(IReadOnlyList<string> lines, int resolution, double degrees = 0, PixelFormat format = PixelFormat.Rgb24)
    {
        using var file = new MemoryStream(Write(lines));
        using var document = DocumentOpener.Open(file, cancellation: TestContext.Current.CancellationToken);
        var scale = resolution / 72f;
        var (width, height) = ((int)(Width * scale), (int)(Height * scale));
        var image = PixelImage.Create(width, height, PixelFormat.Rgb24);
        image.Pixels.Span.Fill(byte.MaxValue);
        var toTarget = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateRotation((float)(degrees * Math.PI / 180), new(width / 2f, height / 2f));
        document.DrawPage(0, image, toTarget, new(0, 0, width, height), TestContext.Current.CancellationToken);
        return format == PixelFormat.Rgb24 ? image : ToGray(image);
    }

    private static PixelImage ToGray(PixelImage image)
    {
        var gray = PixelImage.Create(image.Width, image.Height, PixelFormat.Gray8);
        for (var i = 0; i < gray.Pixels.Length; i++) gray.Pixels.Span[i] = image.Pixels.Span[i * 3];
        return gray;
    }

    private static byte[] Write(IReadOnlyList<string> lines)
    {
        var text = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Replace(@"\", @"\\", StringComparison.Ordinal).Replace("(", @"\(", StringComparison.Ordinal).Replace(")", @"\)", StringComparison.Ordinal);
            text.Append(CultureInfo.InvariantCulture, $"BT /F {FontSize} Tf {Left} {Height - FirstLine - i * Spacing} Td ({line}) Tj ET\n");
        }
        return Encoding.Latin1.GetBytes(string.Create(CultureInfo.InvariantCulture, $"""
            %PDF-1.4
            1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj
            2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj
            3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 {Width} {Height}]/Contents 4 0 R/Resources<</Font<</F 5 0 R>>>>>>endobj
            4 0 obj<</Length {text.Length}>>stream
            {text}endstream endobj
            5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/WinAnsiEncoding>>endobj
            trailer<</Root 1 0 R>>
            %%EOF
            """));
    }
}
