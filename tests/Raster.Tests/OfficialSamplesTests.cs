using System.Buffers.Binary;
using System.Text;
using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.Raster.Tests;

/// <summary>
/// The samples of the Printer Working Group, decoded then written again, must give the same files. Their license does
/// not let us copy them here: download and extract one of the archives of https://ftp.pwg.org/pub/pwg/ipp/examples/,
/// then give its folder in PWG_SAMPLES.
/// </summary>
public sealed class OfficialSamplesTests
{
    private const string Folder = "PWG_SAMPLES";

    [Fact]
    public void They_are_written_again_byte_for_byte()
    {
        var folder = Environment.GetEnvironmentVariable(Folder);
        Assert.SkipWhen(string.IsNullOrEmpty(folder), $"{Folder} does not give the folder of the samples.");

        var compared = 0;
        foreach (var path in Directory.EnumerateFiles(folder!, "*.pwg", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var original = File.ReadAllBytes(path);
            if (!IsSupported(original)) continue;
            var written = WriteAgain(original, out var pages);
            Assert.True(original.AsSpan().SequenceEqual(written), $"{Path.GetFileName(path)} differs at byte {original.AsSpan().CommonPrefixLength(written)}.");
            TestContext.Current.TestOutputHelper?.WriteLine($"{Path.GetFileName(path)}: {pages} page(s), {original.Length} bytes, identical");
            compared++;
        }
        Assert.True(compared > 0, $"{folder} has no gray, black or sRGB sample.");
    }

    private static byte[] WriteAgain(byte[] original, out int pageCount)
    {
        var pages = PwgRasterDecoder.Decode(original);
        pageCount = pages.Count;
        using var output = new MemoryStream(original.Length);
        var writer = new PwgRasterWriter(output, Number(original, 452));
        foreach (var page in pages)
        {
            writer.BeginPage(new()
            {
                Width = page.Width, Height = page.Height, ColorSpace = (RasterColorSpace)page.ColorSpace,
                HorizontalResolution = page.HorizontalResolution, VerticalResolution = page.VerticalResolution,
                PageWidth = Number(original, 352), PageHeight = Number(original, 356),
                PageSizeName = Text(original, 1732), MediaType = Text(original, 128),
            });
            var stride = page.Pixels.Length / page.Height;
            for (var y = 0; y < page.Height; y += 100)
                writer.WriteLines(page.Pixels.Span.Slice(y * stride, Math.Min(100, page.Height - y) * stride), TestContext.Current.CancellationToken);
            writer.EndPage();
        }
        writer.Finish();
        return output.ToArray();
    }

    private static bool IsSupported(byte[] file) => Enum.IsDefined((RasterColorSpace)Number(file, 400)) && Number(file, 384) == 8;

    /// <summary>A field of the first page, which all the pages of a sample share.</summary>
    private static int Number(byte[] file, int position) => BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(4 + position));

    private static string Text(byte[] file, int position) => Encoding.ASCII.GetString(file, 4 + position, 64).TrimEnd('\0');
}
