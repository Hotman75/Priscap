using System.Text;
using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Images;
using PrinterApp.Documents.Images.Metadata;

namespace PrinterApp.Documents.Pdf.Writing.Archive;

/// <summary>
/// Writes files to be kept for a long time, as PDF/A-2b: they lean on nothing outside of themselves, colors included.
/// Every page is a picture. The library makes no such file, and the pages of another PDF could hold what is not allowed.
/// </summary>
public static class ArchiveWriter
{
    /// <summary>The sides a page of such a file may have, in points.</summary>
    private const double ShortestSide = 3, LongestSide = 14_400;

    /// <summary>Read by whoever checks that the file can be kept.</summary>
    private const string Metadata = """
        <?xpacket begin="" id="W5M0MpCehiHzreSzNTczkc9d"?>
        <x:xmpmeta xmlns:x="adobe:ns:meta/">
          <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">
            <rdf:Description rdf:about="" xmlns:pdfaid="http://www.aiim.org/pdfa/ns/id/">
              <pdfaid:part>2</pdfaid:part>
              <pdfaid:conformance>B</pdfaid:conformance>
            </rdf:Description>
          </rdf:RDF>
        </x:xmpmeta>
        <?xpacket end="r"?>
        """;

    /// <summary>Whether a page can be written without being drawn.</summary>
    /// <exception cref="DocumentException"/>
    public static bool CanKeep(PageOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return origin.Document is ImageDocument && PdfWriter.CanKeep(origin);
    }

    /// <param name="pages">Their words are left out.</param>
    /// <param name="output">Left open.</param>
    /// <exception cref="DocumentException">A page cannot be read.</exception>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static void Write(IReadOnlyList<PdfPage> pages, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfZero(pages.Count, nameof(pages));
        using var file = new PdfObjects(output, cancellation);
        var (root, tree) = (file.Reserve(), file.Reserve());
        var leaves = new int[pages.Count];
        for (var i = 0; i < pages.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                leaves[i] = Add(file, tree, pages[i]);
            }
            catch (DocumentException e)
            {
                throw DocumentException.OnPage(i, e);
            }
        }
        file.Add(tree, $"<< /Type /Pages /Count {leaves.Length} /Kids [{string.Join(' ', leaves.Select(l => FormattableString.Invariant($"{l} 0 R")))}] >>");
        // Without end of line of another system inside: the source file may have been given some.
        var metadata = file.AddStream($"/Type /Metadata /Subtype /XML", Encoding.UTF8.GetBytes(Metadata.ReplaceLineEndings("\n")));
        var profile = file.AddStream($"/N 3", ColorProfile.Create());
        file.Add(root, $"<< /Type /Catalog /Pages {tree} 0 R /Metadata {metadata} 0 R /OutputIntents [<< /Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB) /Info (sRGB) /DestOutputProfile {profile} 0 R >>] >>");
        file.Finish(root);
    }

    private static int Add(PdfObjects file, int tree, PdfPage page)
    {
        var (size, jpeg, toSeen) = PdfPictures.Find(page);
        var (width, height, colors) = Measure(jpeg);
        var picture = file.AddStream(
            $"/Type /XObject /Subtype /Image /Width {width} /Height {height} /BitsPerComponent 8 /ColorSpace /{(colors == 1 ? "DeviceGray" : "DeviceRGB")} /Filter /DCTDecode",
            jpeg);
        var scale = Fit(size);
        var m = PdfPictures.ToPage(size, toSeen).Then(Affine.Scale(scale, scale));
        var (across, down) = (Math.Max(ShortestSide, size.Width * scale), Math.Max(ShortestSide, size.Height * scale));
        var drawing = FormattableString.Invariant($"q {m.A:0.#####} {m.B:0.#####} {m.C:0.#####} {m.D:0.#####} {m.E:0.#####} {m.F:0.#####} cm /P Do Q");
        var content = file.AddStream($"", Encoding.ASCII.GetBytes(drawing));
        var leaf = file.Reserve();
        file.Add(leaf, $"<< /Type /Page /Parent {tree} 0 R /MediaBox [0 0 {across:0.#####} {down:0.#####}] /Resources << /XObject << /P {picture} 0 R >> >> /Contents {content} 0 R >>");
        return leaf;
    }

    /// <summary>What brings a page within the sides allowed. One far too long for its width keeps a white margin.</summary>
    private static double Fit(PageSize size)
    {
        var (shortest, longest) = (Math.Min(size.Width, size.Height), Math.Max(size.Width, size.Height));
        return Math.Min(Math.Max(1, ShortestSide / shortest), LongestSide / longest);
    }

    /// <summary>From the frame of the picture.</summary>
    private static (int Width, int Height, int Colors) Measure(byte[] jpeg)
    {
        var walker = new JpegWalker(jpeg);
        while (walker.MoveNext())
            if (walker.Marker is >= 0xC0 and <= 0xC2 && walker.Content is [8, var h1, var h2, var w1, var w2, var colors and (1 or 3), ..])
                return ((w1 << 8) | w2, (h1 << 8) | h2, colors);
        throw new DocumentException(DocumentError.Damaged);
    }
}
