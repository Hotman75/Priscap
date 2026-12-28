using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Editing.Tests.Tools;

/// <summary>A scanned A4 page made for a test: paper that is not quite white, with some noise.</summary>
internal sealed class PaperSheet
{
    private const int Dpi = 150;

    private readonly Random _random = new(7);
    private readonly PixelImage _image = PixelImage.Create(1240, 1754, PixelFormat.Gray8);

    public PaperSheet(byte paper = 246)
    {
        foreach (ref var pixel in _image.Pixels.Span) pixel = (byte)(paper + _random.Next(-3, 4));
    }

    /// <summary>In pixels at 150 dpi.</summary>
    public PaperSheet Fill(int x, int y, int width, int height, byte level, int noise = 0)
    {
        for (var line = y; line < y + height; line++)
            foreach (ref var pixel in _image.Line(line).Slice(x, width)) pixel = (byte)Math.Clamp(level + _random.Next(-noise, noise + 1), 0, 255);
        return this;
    }

    /// <summary>Words of uneven length, made of letters of which some rise above the others and a few hang below.</summary>
    public PaperSheet Write(int x, int y, int width, int lines, byte level = 40)
    {
        for (var line = 0; line < lines; line++)
        {
            var end = x + (line % 6 == 5 ? width / 2 : width);
            for (var at = x; at < end - 12; at += _random.Next(6) == 0 ? 20 : 12)
            {
                var (rise, hang) = (_random.Next(3) == 0 ? 8 : 0, _random.Next(9) == 0 ? 6 : 0);
                Fill(at, y + 36 * line - rise, 3, 14 + rise + hang, level);
                Fill(at + 5, y + 36 * line, 3, 14, level);
                Fill(at, y + 36 * line + (_random.Next(2) == 0 ? 0 : 11), 8, 3, level);
            }
        }
        return this;
    }

    /// <summary>From there on, the scanner sees the same line, but for its own noise.</summary>
    public PaperSheet StopAt(int line, int noise = 2)
    {
        var last = _image.Line(line).ToArray();
        for (var y = line + 1; y < _image.Height; y++)
        {
            var copy = _image.Line(y);
            for (var x = 0; x < last.Length; x++) copy[x] = (byte)Math.Clamp(last[x] + _random.Next(-noise, noise + 1), 0, 255);
        }
        return this;
    }

    /// <param name="slant">How askew the page was laid, in degrees, clockwise.</param>
    public WorkingDocument Scan(WorkStore store, double slant = 0, int turns = 0)
    {
        using var file = new MemoryStream();
        JpegEncoder.Encode(_image, new(Dpi, 85), file);
        file.Position = 0;
        var document = store.Create("Scan");
        var page = document.Add(file, cancellation: TestContext.Current.CancellationToken)[0].Id;
        document.Straighten(new HashSet<int> { page }, slant);
        document.Turn(new HashSet<int> { page }, turns);
        return document;
    }
}
