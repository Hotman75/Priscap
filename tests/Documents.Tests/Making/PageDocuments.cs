namespace PrinterApp.Documents.Tests.Making;

/// <summary>Boxes, rotations and sizes of pages.</summary>
internal static class PageDocuments
{
    /// <summary>Red at the bottom left before rotation, blue at the top right, and a thin frame exactly on the edges.</summary>
    public static byte[] Rotated()
    {
        var pdf = new PdfBuilder { Inherited = "/MediaBox [0 0 200.9 120.6]" };
        var font = TestFont.AddTo(pdf);
        foreach (var rotation in new[] { 0, 90, 180, 270 })
        {
            pdf.AddPage($"/Rotate {rotation} /Resources << /Font << /F {font} 0 R >> >>", $"""
                1 0 0 rg 0 0 30 20 re f
                0 0 1 rg 200.9 120.6 m 170.9 120.6 l 200.9 90.6 l f
                0 g BT /F 24 Tf 40 50 Td (TOP {rotation}) Tj ET
                0 0.6 0 RG 4 w 0 0 200.9 120.6 re S
                """);
        }
        return pdf.Build();
    }

    /// <summary>Only what is inside of the green frame may be seen: the rest is orange.</summary>
    public static byte[] OffsetCropBox()
    {
        var pdf = new PdfBuilder { Inherited = "/MediaBox [-20 -10 300 300]" };
        var font = TestFont.AddTo(pdf);
        foreach (var rotation in new[] { 0, 90 })
        {
            pdf.AddPage($"/CropBox [50.5 70.25 210.5 190.25] /Rotate {rotation} /Resources << /Font << /F {font} 0 R >> >>", """
                1 0.6 0 rg -20 -10 320 310 re f
                1 g 50.5 70.25 160 120 re f
                0 g BT /F 24 Tf 62 130 Td (INSIDE) Tj ET
                1 0 0 rg 50.5 70.25 20 20 re f
                0 0.6 0 RG 4 w 50.5 70.25 160 120 re S
                """);
        }
        return pdf.Build();
    }

    /// <summary>A4 upright and lying, A5, US Letter.</summary>
    public static byte[] MixedSizes()
    {
        var pdf = new PdfBuilder();
        foreach (var (width, height) in new[] { ("595.276", "841.89"), ("841.89", "595.276"), ("419.528", "595.276"), ("612", "792") })
        {
            pdf.AddPage($"/MediaBox [0 0 {width} {height}]", $"""
                0.2 0.4 0.8 RG 20 w 40 40 m {width} {height} l S
                0.9 g 72 72 144 144 re f
                0 G 6 w 3 3 {width} {height} re S
                """);
        }
        return pdf.Build();
    }

    public static byte[] NoPages() => new PdfBuilder().Build();

    public static byte[] AbsurdSizes()
    {
        var pdf = new PdfBuilder();
        foreach (var box in new[]
        {
            "[0 0 0 0]", "[0 0 0.5 100]", "[0 0 99999999999 99999999999]", "[0 0 1e999 100]", "[100 100 -100 -100]",
            "[-2147483648 -2147483648 2147483647 2147483647]", "[0 0 500000 2]", "(none)", "[0 0]",
        })
            pdf.AddPage($"/MediaBox {box}", "0 0 1 rg 0 0 1000000 1000000 re f");
        return pdf.Build();
    }
}
