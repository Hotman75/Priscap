namespace PrinterApp.Documents.Tests.Making;

internal static class TextDocuments
{
    public static byte[] EmbeddedFont(string? password = null)
    {
        var pdf = new PdfBuilder { Encryption = password is null ? null : new PdfEncryption(password) };
        var font = TestFont.AddTo(pdf);
        pdf.AddPage($"/MediaBox [0 0 240 120] /Resources << /Font << /F {font} 0 R >> >>", """
            BT /F 24 Tf 15 80 Td (PRINTED TEST) Tj ET
            BT /F 12 Tf 15 58 Td (PRINTED TEST 0123) Tj ET
            BT /F 6 Tf 15 45 Td (SMALL LETTERS ARE READ AS LONG AS LINES STAND APART) Tj ET
            1 0 0 rg BT /F 10 Tf 0.966 0.259 -0.259 0.966 20 12 Tm (LEANING) Tj ET
            0 0 1 RG 0.5 w BT 1 Tr /F 24 Tf 130 15 Td (LINE) Tj ET
            """);
        return pdf.Build();
    }

    /// <summary>Each reader draws the 14 standard fonts with what the computer has.</summary>
    public static byte[] StandardFonts()
    {
        var pdf = new PdfBuilder();
        string[] names = ["Helvetica", "Times-Roman", "Courier", "Helvetica-Bold"];
        var fonts = string.Join(' ', names.Select((n, i) => $"/F{i} << /Type /Font /Subtype /Type1 /BaseFont /{n} /Encoding /WinAnsiEncoding >>"));
        var lines = names.Select((n, i) => $"BT /F{i} 18 Tf 10 {95 - i * 25} Td (Standard \xE9\xE0 {i}) Tj ET");
        pdf.AddPage($"/MediaBox [0 0 200 120] /Resources << /Font << {fonts} >> >>", string.Join('\n', lines));
        return pdf.Build();
    }
}
