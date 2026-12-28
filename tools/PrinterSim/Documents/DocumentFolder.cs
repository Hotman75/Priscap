using System.Text.Json;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>Writes a received document as it is, its pages as PNG images, and a summary.</summary>
internal static class DocumentFolder
{
    private const int InvertedGray = 3;
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static void Save(string folder, ReceivedDocument document)
    {
        Directory.CreateDirectory(folder);
        var root = Path.Combine(folder, $"job-{document.JobId:0000}");
        File.WriteAllBytes($"{root}.{DocumentFormats.Extension(document.Format)}", document.Data.Span);
        foreach (var (index, page) in document.ReadPages().Index())
        {
            if (ToImage(page) is { } image)
                File.WriteAllBytes($"{root}-p{index + 1}.png", PngEncoder.Encode(image, page.HorizontalResolution));
        }
        var summary = new
        {
            format = document.Format,
            bytes = document.Data.Length,
            pages = document.PageCount,
            attributes = document.Attributes.ToDictionary(a => a.Name, a => a.Values.Select(v => v.ToString())),
        };
        File.WriteAllBytes($"{root}.json", JsonSerializer.SerializeToUtf8Bytes(summary, Indented));
    }

    /// <returns>Null for pixels a PNG image cannot hold, such as CMYK.</returns>
    private static PixelImage? ToImage(RasterPage page) => (page.ColorSpace, page.BitsPerPixel) switch
    {
        (18, 8) => new(page.Width, page.Height, 1, page.Pixels),
        (InvertedGray, 8) => new(page.Width, page.Height, 1, page.Pixels.ToArray().Select(p => (byte)~p).ToArray()),
        (1 or 19 or 20, 24) => new(page.Width, page.Height, 3, page.Pixels),
        _ => null,
    };
}
