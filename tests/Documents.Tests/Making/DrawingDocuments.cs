using System.Globalization;
using System.Text;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>Colors, transparency, thin lines and pictures inside of a PDF.</summary>
internal static class DrawingDocuments
{
    public static byte[] Transparency()
    {
        var pdf = new PdfBuilder();
        var shading = "<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [130 0 190 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >> /Extend [true true] >>";
        var mask = pdf.AddStream(
            $"/Type /XObject /Subtype /Form /BBox [0 0 200 120] /Group << /S /Transparency /CS /DeviceGray >> /Resources << /Shading << /S {shading} >> >>", "/S sh");
        var group = pdf.AddStream("/Type /XObject /Subtype /Form /BBox [0 0 200 120] /Group << /S /Transparency /I true >>",
            "1 0 0 rg 70 60 30 30 re f 0 0 1 rg 85 45 30 30 re f");
        pdf.AddPage($"""
            /MediaBox [0 0 200 120] /Resources << /XObject << /G {group} 0 R >> /ExtGState <<
            /Half << /ca 0.5 >> /Multiply << /BM /Multiply >> /Fade << /SMask << /S /Luminosity /G {mask} 0 R >> >> >> >>
            """, """
            0.8 g 0 20 200 15 re f
            q /Half gs 1 0 0 rg 10 60 30 30 re f 0 0 1 rg 25 45 30 30 re f Q
            q /Half gs /G Do Q
            q /Multiply gs 1 1 0 rg 10 10 40 30 re f 0 1 1 rg 30 5 40 25 re f Q
            q /Fade gs 0 0.5 0 rg 130 45 60 50 re f Q
            """);
        return pdf.Build();
    }

    public static byte[] FineLines()
    {
        var pdf = new PdfBuilder();
        var content = new StringBuilder();
        foreach (var (width, i) in new[] { 0, 0.1, 0.25, 0.5, 1 }.Select((w, i) => (w, i)))
            content.Append(CultureInfo.InvariantCulture, $"{width} w {10 + i * 9} 10 m {10 + i * 9} 110 l S 60 {10 + i * 9} m 110 {13 + i * 9} l S\n");
        content.Append("0.2 w\n");
        for (var i = 0; i < 36; i++)
            content.Append(CultureInfo.InvariantCulture, $"155 60 m {155 + 40 * Math.Cos(i * Math.PI / 18):F3} {60 + 40 * Math.Sin(i * Math.PI / 18):F3} l S\n");
        content.Append("0.3 w 85 85 m 105 85 105 110 85 110 c 65 110 65 85 85 85 c S\n");
        pdf.AddPage("/MediaBox [0 0 200 120]", content.ToString());
        return pdf.Build();
    }

    /// <summary>The four inks alone, by pairs, then all together, and at the bottom three ways to write black.</summary>
    public static byte[] Cmyk()
    {
        var pdf = new PdfBuilder();
        string[] inks = ["1 0 0 0", "0 1 0 0", "0 0 1 0", "0 0 0 1", "1 1 0 0", "0 1 1 0", "1 0 1 0", "1 1 1 1", "0.5 0 0 0", "0 0.5 0 0", "0 0 0.5 0", "0 0 0 0.5"];
        var swatches = inks.Select((ink, i) => $"{ink} k {10 + i % 4 * 46} {90 - i / 4 * 28} 40 24 re f");
        pdf.AddPage("/MediaBox [0 0 200 120]", string.Join('\n', swatches) + "\n0 g 10 5 40 20 re f 0 0 0 rg 56 5 40 20 re f 0 0 0 1 k 102 5 40 20 re f");
        return pdf.Build();
    }

    /// <summary>
    /// Rings finer and finer: badly reduced, they show other rings which do not exist. Then a checkered
    /// pattern to enlarge, and a stencil.
    /// </summary>
    public static byte[] Pictures()
    {
        var pdf = new PdfBuilder();
        var rings = pdf.AddStream(Picture(Rings.Size, Rings.Size, "/ColorSpace /DeviceGray /BitsPerComponent 8"), Rings.Gray());
        var small = pdf.AddStream(Picture(2, 2, "/ColorSpace /DeviceRGB /BitsPerComponent 8"), [255, 0, 0, 0, 160, 0, 0, 0, 255, 0, 0, 0]);
        var stencil = pdf.AddStream(Picture(8, 8, "/ImageMask true /BitsPerComponent 1"), [0xFE, 0xFC, 0xF8, 0xF0, 0xE0, 0xC0, 0x80, 0x00]);
        pdf.AddPage($"/MediaBox [0 0 200 120] /Resources << /XObject << /R {rings} 0 R /S {small} 0 R /M {stencil} 0 R >> >>", """
            q 100 0 0 100 10 10 cm /R Do Q
            q 40 0 0 40 120 70 cm /S Do Q
            q 0.5 0 0.5 rg 28 28 -28 28 158 10 cm /M Do Q
            """);
        return pdf.Build();

        static string Picture(int width, int height, string format) => $"/Type /XObject /Subtype /Image /Width {width} /Height {height} {format}";
    }
}
