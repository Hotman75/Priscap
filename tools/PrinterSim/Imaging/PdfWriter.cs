using System.Globalization;
using System.Text;

namespace PrinterApp.PrinterSim.Imaging;

/// <summary>A PDF file with one page that holds one JPEG image.</summary>
internal static class PdfWriter
{
    private const double PointsPerInch = 72;

    public static byte[] Wrap(ReadOnlySpan<byte> jpeg, PixelImage image, int dotsPerInch)
    {
        var size = string.Create(CultureInfo.InvariantCulture,
            $"{image.Width * PointsPerInch / dotsPerInch:0.###} {image.Height * PointsPerInch / dotsPerInch:0.###}");
        var content = $"q {size.Replace(" ", " 0 0 ", StringComparison.Ordinal)} 0 0 cm /Im0 Do Q";
        var colors = image.Channels == 1 ? "/DeviceGray" : "/DeviceRGB";

        using var output = new MemoryStream();
        var offsets = new List<long>();
        Write("%PDF-1.4\n");
        Begin("<< /Type /Catalog /Pages 2 0 R >>");
        End();
        Begin("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        End();
        Begin($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {size}] /Contents 4 0 R /Resources << /XObject << /Im0 5 0 R >> >> >>");
        End();
        Begin($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
        End();
        Begin($"<< /Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} /ColorSpace {colors} "
            + $"/BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
        output.Write(jpeg);
        Write("\nendstream");
        End();

        var table = output.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Write($"{offset:0000000000} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{table}\n%%EOF\n");
        return output.ToArray();

        void Begin(string text)
        {
            offsets.Add(output.Position);
            Write($"{offsets.Count} 0 obj\n{text}");
        }

        void End() => Write("\nendobj\n");

        void Write(string text) => output.Write(Encoding.ASCII.GetBytes(text));
    }
}
