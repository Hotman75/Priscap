using System.Text;
using PrinterApp.Documents;
using PrinterApp.Editing;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Export.Tests.Tools;

public abstract class ExportTest : EditingTest
{
    internal static byte[] Pdf(IOpenDocument document, PdfExportSettings? settings = null) => Pdf(document, settings ?? new(), out _);

    internal static byte[] Pdf(IOpenDocument document, PdfExportSettings settings, out PdfExportResult result)
    {
        var file = new MemoryStream();
        result = PdfExporter.Write(document, settings, file, Token);
        if (result.Fits) Assert.Equal(result.Bytes, file.Length);
        else Assert.Equal(0, file.Length);
        return file.ToArray();
    }

    internal static byte[] Jpeg(IOpenDocument document, int page = 0)
    {
        var file = new MemoryStream();
        PictureExporter.WriteJpeg(document, page, file, Token);
        return file.ToArray();
    }

    internal static IOpenDocument Reopen(byte[] file) => DocumentOpener.Open(new MemoryStream(file, writable: false), null, Token);

    internal static IOpenDocument OpenFixture(string name, string? password = null) => DocumentOpener.Open(Samples.Document(name), password, Token);

    internal WorkingDocument Import(string name)
    {
        var document = Store().Create("Import");
        using var file = File.OpenRead(Samples.Document(name));
        document.Add(file, cancellation: Token);
        return document;
    }

    internal WorkingDocument Photos(int count)
    {
        var work = Store().Create("Photos");
        for (var i = 0; i < count; i++) work.Add(new MemoryStream(Noise()), cancellation: Token);
        return work;
    }

    internal static bool Contains(byte[] file, string text) => file.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    /// <summary>A photo-like page, that no compression makes light.</summary>
    internal static byte[] Noise(int width = 1000, int height = 1400, int resolution = 200)
    {
        var image = PixelImage.Create(width, height, PixelFormat.Rgb24);
        new Random(7).NextBytes(image.Pixels.Span);
        var file = new MemoryStream();
        JpegEncoder.Encode(image, new(resolution, 90), file);
        return file.ToArray();
    }

    /// <summary>How far two images are from each other, on average, from 0 to 255.</summary>
    internal static double Distance(PixelImage a, PixelImage b)
    {
        Assert.Equal((a.Width, a.Height), (b.Width, b.Height));
        var x = a.Pixels.Span;
        var y = b.Pixels.Span;
        long sum = 0;
        for (var i = 0; i < x.Length; i++) sum += Math.Abs(x[i] - y[i]);
        return (double)sum / x.Length;
    }
}
