using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Export;
using PrinterApp.Imaging;
using PrinterApp.WindowsOcr.Tests.Tools;

namespace PrinterApp.WindowsOcr.Tests;

/// <summary>Reads for real, with what is installed in Windows. Skipped where French is not.</summary>
public sealed class WindowsTextRecognizerTests
{
    private static readonly string[] Letter =
    [
        "Madame, Monsieur,",
        "Nous avons bien reçu votre demande du 14 mars 2026 et nous vous en remercions.",
        "Le montant à régler est de 1 284,50 euros, à payer avant la fin du mois prochain.",
        "Vous trouverez ci-joint la facture ainsi que les conditions générales de vente.",
        "La réparation de la chaudière a été effectuée par un technicien agréé le 3 février.",
        "En cas de problème, notre équipe reste à votre écoute du lundi au vendredi.",
        "Pour toute question, écrivez à l'adresse indiquée au dos de cette lettre.",
        "Le contrat prévoit une visite chaque année, sans frais supplémentaires.",
        "Merci de conserver ce document : il vous sera demandé lors du prochain contrôle.",
        "Les pièces remplacées sont garanties pendant deux ans à partir de cette date.",
        "Veuillez agréer, Madame, Monsieur, nos salutations distinguées.",
    ];

    private readonly WindowsTextRecognizer _recognizer = new();

    [Theory]
    [InlineData(300, PixelFormat.Rgb24)]
    [InlineData(300, PixelFormat.Gray8)]
    [InlineData(200, PixelFormat.Gray8)]
    public void A_clean_letter_is_read_almost_without_a_mistake(int resolution, PixelFormat format)
    {
        var words = Read(TypedPage.Draw(Letter, resolution, format: format));

        var share = ShareRead(words);
        TestContext.Current.TestOutputHelper?.WriteLine($"{share:P1} : {string.Join(' ', words.Select(w => w.Text))}");
        Assert.True(share > 0.95, $"{share:P1} of the text was read.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-6)]
    [InlineData(12)]
    public void Each_word_stands_where_it_is_on_the_page(double degrees)
    {
        var words = Read(TypedPage.Draw(Letter, 300, degrees));

        // The first letters of the first and of the last line, brought where the sheet leans.
        foreach (var (text, line) in new[] { ("Madame,", 0), ("Veuillez", Letter.Length - 1) })
        {
            var word = words.First(w => w.Text == text);
            var (x, y) = Lean(TypedPage.Left, TypedPage.FirstLine + line * TypedPage.Spacing, degrees);
            var (startX, startY) = (word.Start.X * TypedPage.Width, word.Start.Y * TypedPage.Height);
            TestContext.Current.TestOutputHelper?.WriteLine($"{text} expected {x:F1};{y:F1} got {startX:F1};{startY:F1}");
            Assert.True(Math.Abs(startX - x) < 4 && Math.Abs(startY - y) < 5, $"{text}: expected {x:F1};{y:F1}, got {startX:F1};{startY:F1}.");
            var lean = Math.Atan2((word.End.Y - word.Start.Y) * TypedPage.Height, (word.End.X - word.Start.X) * TypedPage.Width) * 180 / Math.PI;
            Assert.InRange(lean, degrees - 1, degrees + 1);
        }
    }

    /// <summary>The file is kept in the folder named by PDF_SAMPLES, for other readers to be tried on it.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(150_000)]
    public void A_scanned_letter_becomes_a_pdf_whose_text_is_found(int? maximumBytes)
    {
        SkipWithoutFrench();
        var cancel = TestContext.Current.CancellationToken;
        using var picture = new MemoryStream();
        JpegEncoder.Encode(TypedPage.Draw(Letter, 300), new(300, 85), picture);
        using var scan = DocumentOpener.Open(new MemoryStream(picture.ToArray()), cancellation: cancel);

        var words = PageText.Read(scan, 0, _recognizer, _recognizer.Choose("fr")!, cancel);
        using var file = new MemoryStream();
        var result = PdfExporter.Write(scan, new(MaximumBytes: maximumBytes) { Words = [words] }, file, cancel);

        if (Environment.GetEnvironmentVariable("PDF_SAMPLES") is { } folder) File.WriteAllBytes(Path.Combine(folder, $"letter-{maximumBytes ?? 0}.pdf"), file.ToArray());
        Assert.True(result.Fits);
        var text = PdfText.Read(file.ToArray());
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        Assert.Contains("Nous avons bien reçu votre demande du 14 mars 2026", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_blank_page_has_no_word() => Assert.Empty(Read(TypedPage.Draw([], 100)));

    [Fact]
    public void A_language_that_is_not_there_is_replaced()
    {
        SkipWithoutFrench();
        Assert.NotNull(_recognizer.Choose("tlh"));
    }

    private IReadOnlyList<PageWord> Read(PixelImage picture)
    {
        SkipWithoutFrench();
        return _recognizer.Read(picture, _recognizer.Choose("fr")!, TestContext.Current.CancellationToken);
    }

    private void SkipWithoutFrench() =>
        Assert.SkipUnless(_recognizer.Choose("fr")?.StartsWith("fr", StringComparison.OrdinalIgnoreCase) == true, "Windows does not read French on this computer.");

    /// <summary>One minus the share of letters to change, spaces left aside.</summary>
    private static double ShareRead(IReadOnlyList<PageWord> words)
    {
        var expected = string.Concat(Letter).Replace(" ", "", StringComparison.Ordinal);
        var read = string.Concat(words.Select(w => w.Text));
        return 1 - (double)Distance(expected, read) / expected.Length;
    }

    private static int Distance(string from, string to)
    {
        var row = Enumerable.Range(0, to.Length + 1).ToArray();
        for (var i = 1; i <= from.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= to.Length; j++)
                (corner, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (from[i - 1] == to[j - 1] ? 0 : 1)));
        }
        return row[^1];
    }

    private static (double X, double Y) Lean(double x, double y, double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var (fromX, fromY) = (x - TypedPage.Width / 2, y - TypedPage.Height / 2);
        return (fromX * cos - fromY * sin + TypedPage.Width / 2, fromX * sin + fromY * cos + TypedPage.Height / 2);
    }
}
