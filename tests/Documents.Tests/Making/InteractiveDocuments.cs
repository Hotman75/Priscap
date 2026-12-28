namespace PrinterApp.Documents.Tests.Making;

/// <summary>What is added over the content of a page: form fields, annotations, layers.</summary>
internal static class InteractiveDocuments
{
    private const int Print = 4;
    private const int Hidden = 2;
    private const int NoView = 32;

    /// <summary>The first line has a drawn value, the second leaves it to the reader; the red fields must not be printed.</summary>
    public static byte[] FilledForm()
    {
        var pdf = new PdfBuilder();
        var font = TestFont.AddTo(pdf);
        var resources = $"/Resources << /Font << /F {font} 0 R >> >>";
        var drawn = Box(pdf, 80, 16, "0 0.5 0", resources, "BT /F 10 Tf 3 4 Td (DRAWN) Tj ET");
        var ticked = Box(pdf, 16, 16, "0 0.5 0", "", "2 w 3 3 m 13 13 l 3 13 m 13 3 l S");
        var empty = Box(pdf, 16, 16, "0 0.5 0", "", "");
        var forbidden = Box(pdf, 80, 16, "1 0 0", "", "1 0 0 rg 0 0 80 16 re f");
        int[] fields =
        [
            Field("/FT /Tx /T (a) /V (DRAWN)", "10 90 90 106", Print, $"/AP << /N {drawn} 0 R >>"),
            Field("/FT /Tx /T (b) /V (READER)", "10 65 90 81", Print, "/DA (/F 10 Tf 0 0 1 rg) /MK << /BC [0 0 1] >>"),
            Field("/FT /Btn /T (c) /V /Yes", "110 90 126 106", Print, $"/AS /Yes /AP << /N << /Yes {ticked} 0 R /Off {empty} 0 R >> >>"),
            Field("/FT /Btn /T (d) /V /Off", "140 90 156 106", Print, $"/AS /Off /AP << /N << /Yes {ticked} 0 R /Off {empty} 0 R >> >>"),
            Field("/FT /Btn /Ff 65536 /T (e)", "10 40 90 56", 0, $"/AP << /N {forbidden} 0 R >>"),
            Field("/FT /Btn /Ff 65536 /T (f)", "110 40 190 56", Print | NoView, $"/AP << /N {drawn} 0 R >>"),
            Field("/FT /Btn /Ff 65536 /T (g)", "10 15 90 31", Print | Hidden, $"/AP << /N {forbidden} 0 R >>"),
        ];
        var list = string.Join(' ', fields.Select(f => $"{f} 0 R"));
        pdf.Catalog = $"/AcroForm << /NeedAppearances true /Fields [{list}] /DA (/F 10 Tf 0 g) /DR << /Font << /F {font} 0 R >> >> >>";
        pdf.AddPage($"/MediaBox [0 0 200 120] /Annots [{list}]", "0.9 g 0 0 200 8 re f");
        return pdf.Build();

        int Field(string field, string place, int flags, string look) =>
            pdf.Add($"<< /Type /Annot /Subtype /Widget {field} /Rect [{place}] /F {flags} {look} >>");
    }

    /// <summary>Highlight, note frame and stamp are printed; what is red must not be.</summary>
    public static byte[] Annotations()
    {
        var pdf = new PdfBuilder();
        var font = TestFont.AddTo(pdf);
        var stamp = Box(pdf, 80, 30, "0.5 0 0.5", $"/Resources << /Font << /F {font} 0 R >> >>", "BT /F 18 Tf 8 8 Td (STAMP) Tj ET");
        var forbidden = Box(pdf, 80, 30, "1 0 0", "", "1 0 0 rg 0 0 80 30 re f");
        var action = pdf.Add("<< /S /JavaScript /JS (while (true) {}) >>");
        pdf.Catalog = $"/OpenAction {action} 0 R";
        pdf.AddPage($"""
            /MediaBox [0 0 200 120] /Resources << /Font << /F {font} 0 R >> >> /AA << /O {action} 0 R >> /Annots [
            << /Type /Annot /Subtype /Highlight /F 4 /Rect [10 85 100 105] /QuadPoints [10 105 100 105 10 85 100 85] /C [1 1 0] >>
            << /Type /Annot /Subtype /Square /F 4 /Rect [120 80 190 110] /C [0 0 1] /BS << /W 2 >> >>
            << /Type /Annot /Subtype /Stamp /F 4 /Rect [10 40 90 70] /AP << /N {stamp} 0 R >> >>
            << /Type /Annot /Subtype /Stamp /F 0 /Rect [110 40 190 70] /AP << /N {forbidden} 0 R >> >>
            << /Type /Annot /Subtype /Stamp /F 6 /Rect [10 5 90 35] /AP << /N {forbidden} 0 R >> >> ]
            """, "BT /F 18 Tf 12 88 Td (PRINTED) Tj ET");
        return pdf.Build();
    }

    /// <summary>A layer for paper only in green, a layer for the screen only in red.</summary>
    public static byte[] Layers()
    {
        var pdf = new PdfBuilder();
        var paper = Layer("ON", "OFF");
        var screen = Layer("OFF", "ON");
        var both = $"[{paper} 0 R {screen} 0 R]";
        pdf.Catalog = $"/OCProperties << /OCGs {both} /D << /Order {both} /AS [<< /Event /Print /Category [/Print] /OCGs {both} >> << /Event /View /Category [/View] /OCGs {both} >>] >> >>";
        pdf.AddPage($"/MediaBox [0 0 200 120] /Resources << /Properties << /P {paper} 0 R /S {screen} 0 R >> >>",
            "/OC /P BDC 0 0.6 0 rg 10 10 80 100 re f EMC /OC /S BDC 1 0 0 rg 110 10 80 100 re f EMC");
        return pdf.Build();

        int Layer(string print, string view) =>
            pdf.Add($"<< /Type /OCG /Name (layer) /Usage << /Print << /PrintState /{print} >> /View << /ViewState /{view} >> >> >>");
    }

    /// <summary>A layer in green, and one in red that the document hides. The second page has none.</summary>
    public static byte[] HiddenLayer()
    {
        var pdf = new PdfBuilder();
        var shown = pdf.Add("<< /Type /OCG /Name (shown) >>");
        var hidden = pdf.Add("<< /Type /OCG /Name (hidden) >>");
        pdf.Catalog = $"/OCProperties << /OCGs [{shown} 0 R {hidden} 0 R] /D << /OFF [{hidden} 0 R] >> >>";
        pdf.AddPage($"/MediaBox [0 0 200 120] /Resources << /Properties << /S {shown} 0 R /H {hidden} 0 R >> >>",
            "/OC /S BDC 0 0.6 0 rg 10 10 80 100 re f EMC /OC /H BDC 1 0 0 rg 110 10 80 100 re f EMC");
        pdf.AddPage("/MediaBox [0 0 200 120]", "0 0 1 rg 10 10 80 100 re f");
        return pdf.Build();
    }

    /// <summary>The drawing of an annotation: a frame of one color, and something inside.</summary>
    private static int Box(PdfBuilder pdf, int width, int height, string color, string entries, string content) =>
        pdf.AddStream($"/Type /XObject /Subtype /Form /BBox [0 0 {width} {height}] {entries}",
            $"{color} RG 1 w 0.5 0.5 {width - 1} {height - 1} re S {content}");
}
