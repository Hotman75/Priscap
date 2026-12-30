using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>
/// The words of a file, laid over the pictures they were read on: they are not seen, but they are found and copied.
/// It is made, used and closed inside of the lock of the library.
/// </summary>
internal sealed class PdfWords : IDisposable
{
    /// <summary>A page is as many steps wide and high: a word is placed to a hundredth of a point on the longest page.</summary>
    private const int Steps = 1 << 24;

    private const int MostCodes = ushort.MaxValue;

    private readonly PdfiumNewDocumentHandle _document;
    private readonly Dictionary<Rune, ushort> _codes = [];
    private readonly nint _font;

    /// <param name="pages">All those of the file: they share one font.</param>
    public PdfWords(PdfiumNewDocumentHandle document, IEnumerable<PdfPage> pages)
    {
        _document = document;
        // Always there, for the space after a word.
        _codes.Add(new(' '), 1);
        foreach (var rune in pages.SelectMany(p => p.Words).SelectMany(w => w.Text.EnumerateRunes()))
            if (_codes.Count < MostCodes) _codes.TryAdd(rune, (ushort)(_codes.Count + 1));
        _font = LoadFont();
    }

    public void Dispose() => Pdfium.CloseFont(_font);

    /// <param name="at">A page of the file, already laid as it is to be seen.</param>
    public void Lay(int at, IReadOnlyList<PageWord> words)
    {
        var page = Pdfium.LoadPage(_document, at);
        if (page == 0) throw new DocumentException(DocumentError.Damaged);
        try
        {
            foreach (var word in words) Lay(page, word);
            if (Pdfium.WriteContent(page) == 0) throw new DocumentException(DocumentError.TooLarge);
        }
        finally
        {
            Pdfium.ClosePage(page);
        }
    }

    private unsafe void Lay(nint page, PageWord word)
    {
        var isRightToLeft = WritingDirection.IsRightToLeft(word.Text);
        var signs = isRightToLeft ? WritingDirection.AsSeen(word.Text) : word.Text.EnumerateRunes();
        List<uint> codes = [.. signs.Where(_codes.ContainsKey).Select(r => (uint)_codes[r])];
        if (codes.Count == 0) return;
        var width = codes.Count * BoxFont.Advance;

        var start = Find(page, word.Start);
        var end = Find(page, word.End);
        var top = Find(page, word.Top);
        var (c, d) = (top.X - start.X, top.Y - start.Y);
        var (a, b) = ((end.X - start.X) / width, (end.Y - start.Y) / width);
        // Flattened on a line: it could be neither found nor selected.
        if (Math.Abs(a * d - b * c) < 1e-6) return;
        if (word.IsFollowedBySpace)
        {
            // On the side where the reading goes on.
            codes.Insert(isRightToLeft ? 0 : codes.Count, _codes[new(' ')]);
            if (isRightToLeft) start = (start.X - a * BoxFont.Advance, start.Y - b * BoxFont.Advance);
        }

        var text = Pdfium.CreateText(_document, _font, 1);
        if (text == 0) throw new DocumentException(DocumentError.TooLarge);
        var isSet = false;
        fixed (uint* first = codes.ToArray()) isSet = Pdfium.SetTextCodes(text, first, (nuint)codes.Count) != 0;
        if (!isSet || Pdfium.SetTextMode(text, PdfiumConstants.TextInvisible) == 0)
        {
            Pdfium.DestroyObject(text);
            throw new InvalidOperationException("A word could not be written.");
        }
        Pdfium.TransformObject(text, a, b, c, d, start.X, start.Y);
        Pdfium.InsertObject(page, text);
    }

    /// <summary>Through the page as it is seen: the file has its own rotation, and its own origin.</summary>
    private static (double X, double Y) Find(nint page, PagePoint point)
    {
        if (Pdfium.ToPage(page, 0, 0, Steps, Steps, 0, ToSteps(point.X), ToSteps(point.Y), out var x, out var y) == 0)
            throw new DocumentException(DocumentError.Damaged);
        return (x, y);

        static int ToSteps(double fraction) => (int)Math.Round(Math.Clamp(fraction, 0, 1) * Steps);
    }

    private unsafe nint LoadFont()
    {
        var file = BoxFont.Create();
        var signs = new byte[(_codes.Count + 1) * 2];
        for (var code = 1; code <= _codes.Count; code++) BinaryPrimitives.WriteUInt16BigEndian(signs.AsSpan(code * 2), BoxFont.Sign);
        fixed (byte* content = file)
        fixed (byte* map = signs)
        {
            var font = Pdfium.LoadFont(_document, content, (uint)file.Length, WriteMeanings(), map, (uint)signs.Length);
            return font != 0 ? font : throw new InvalidOperationException("The font of the words could not be made.");
        }
    }

    /// <summary>Which character each code stands for, in the language of the format.</summary>
    private string WriteMeanings()
    {
        const int MostInBlock = 100;
        var map = new StringBuilder("""
            /CIDInit /ProcSet findresource begin
            12 dict begin
            begincmap
            /CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def
            /CMapName /Adobe-Identity-UCS def
            /CMapType 2 def
            1 begincodespacerange
            <0000> <FFFF>
            endcodespacerange

            """);
        foreach (var block in _codes.Chunk(MostInBlock))
        {
            map.Append(CultureInfo.InvariantCulture, $"{block.Length} beginbfchar\n");
            foreach (var (rune, code) in block)
                map.Append(CultureInfo.InvariantCulture, $"<{code:X4}> <{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(rune.ToString()))}>\n");
            map.Append("endbfchar\n");
        }
        return map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
    }
}
