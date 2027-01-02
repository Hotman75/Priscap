using System.Globalization;
using System.Text;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Upkeep;

/// <summary>
/// Makes the page that shows how each ink prints, for any printer: thin lines that a clogged nozzle breaks, a small
/// filled band where a missing line shows white, and upright lines that double when the heads are out of line.
/// </summary>
internal static class TestPage
{
    private const double PointsPerMillimeter = 72 / 25.4, Side = 57, Top = 64, Step = 128, LetterWidth = 42;

    private const int Lines = 4, Uprights = 24;

    /// <summary>Black, cyan, magenta, yellow: as pure as a document in RGB can ask for.</summary>
    private static readonly string[] Inks = ["0 0 0", "0 1 1", "1 0 1", "1 1 0"];

    /// <param name="letters">One for each ink.</param>
    /// <param name="hasColor">Without it, only the black is drawn, and a gray that shows an uneven toner.</param>
    /// <returns>A PDF of one page.</returns>
    public static byte[] Make(PaperSize paper, string letters, bool hasColor)
    {
        double width = paper.Width * PointsPerMillimeter, height = paper.Height * PointsPerMillimeter;
        // A small sheet holds the same page, smaller.
        var scale = Math.Min(1, Math.Min(width / 420, height / (Top * 2 + Step * Inks.Length)));
        var page = new StringBuilder();
        page.AppendLine(Invariant($"{scale:0.####} 0 0 {scale:0.####} 0 {height:0.##} cm"));
        var length = width / scale - Side * 2 - LetterWidth;
        for (var i = 0; i < (hasColor ? Inks.Length : 1); i++) Draw(page, letters[i], Inks[i], Top + i * Step, length);
        if (!hasColor) page.AppendLine(Invariant($"0.75 0.75 0.75 rg {Side + LetterWidth:0.##} {-(Top + Step + 60):0.##} {length:0.##} 60 re f"));
        return Pdf(width, height, page.ToString());
    }

    private static void Draw(StringBuilder page, char letter, string ink, double top, double length)
    {
        const double left = Side + LetterWidth, lineGap = 9, band = 14;
        // Yellow letters cannot be read: they are all black.
        page.AppendLine(Invariant($"0 0 0 rg BT /F1 22 Tf {Side:0.##} {-(top + 22):0.##} Td ({letter}) Tj ET"));
        page.Append(ink).AppendLine(" rg");
        for (var i = 0; i < Lines; i++) Fill(page, left, top + i * lineGap, length, 1);
        Fill(page, left, top + Lines * lineGap + 4, length, band);
        for (var i = 0; i < Uprights; i++) Fill(page, left + i * (length - 1) / (Uprights - 1), top + Lines * lineGap + band + 12, 1, 22);
    }

    private static void Fill(StringBuilder page, double x, double top, double width, double height) =>
        page.AppendLine(Invariant($"{x:0.##} {-(top + height):0.##} {width:0.##} {height:0.##} re f"));

    private static byte[] Pdf(double width, double height, string content)
    {
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            Invariant($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {width:0.##} {height:0.##}] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>"),
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
        ];
        var file = new StringBuilder("%PDF-1.4\n");
        var places = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            places.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var table = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var place in places) file.Append(CultureInfo.InvariantCulture, $"{place:0000000000} 00000 n \n");
        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{table}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(file.ToString());
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);
}
