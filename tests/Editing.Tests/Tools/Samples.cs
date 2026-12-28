using PrinterApp.Imaging;
using PrinterApp.Tests;

namespace PrinterApp.Editing.Tests.Tools;

internal static class Samples
{
    /// <summary>
    /// A scanned page 200 points wide and 300 high, at 144 dpi because 72 is taken for unknown: red at the top left,
    /// green at the top right, blue at the bottom left, and at the bottom right a gray that tells which page it is.
    /// </summary>
    public static byte[] Page(int number = 0)
    {
        var image = PixelImage.Create(400, 600, PixelFormat.Rgb24);
        for (var y = 0; y < image.Height; y++)
        {
            var line = image.Line(y);
            for (var x = 0; x < image.Width; x++)
            {
                (line[3 * x], line[3 * x + 1], line[3 * x + 2]) = (x < 200, y < 300) switch
                {
                    (true, true) => ((byte)255, (byte)0, (byte)0),
                    (false, true) => ((byte)0, (byte)255, (byte)0),
                    (true, false) => ((byte)0, (byte)0, (byte)255),
                    _ => (Gray(number), Gray(number), Gray(number)),
                };
            }
        }
        using var file = new MemoryStream();
        JpegEncoder.Encode(image, new(144, 95), file);
        return file.ToArray();
    }

    public static byte Gray(int number) => (byte)(number * 4);

    public static string Document(string name) => Path.Combine(SourceTree.Root, "tests", "Fixtures", "documents", name);
}
