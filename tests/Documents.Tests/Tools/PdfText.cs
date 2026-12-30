using System.Runtime.InteropServices;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Tests.Tools;

/// <summary>The text of a PDF as a reader finds it, whether it is seen or not.</summary>
internal static partial class PdfText
{
    /// <param name="Left">In points from the left of the page as it is seen, as the others from its top.</param>
    internal readonly record struct Sign(char Character, double Left, double Top, double Right, double Bottom);

    public static string Read(byte[] file, int page = 0) => string.Concat(ReadSigns(file, page).Select(s => s.Character));

    public static List<Sign> ReadSigns(byte[] file, int page = 0)
    {
        using var entered = PdfiumLibrary.Enter();
        var pinned = GCHandle.Alloc(file, GCHandleType.Pinned);
        var document = Load(pinned.AddrOfPinnedObject(), (nuint)file.Length, 0);
        var sheet = LoadPage(document, page);
        var text = LoadText(sheet);
        try
        {
            Assert.NotEqual(0, text);
            var (width, height) = (GetWidth(sheet), GetHeight(sheet));
            List<Sign> signs = [];
            for (var i = 0; i < Count(text); i++)
            {
                var character = (char)GetCharacter(text, i);
                _ = GetBox(text, i, out var left, out var right, out var bottom, out var top);
                var (x1, y1) = Find(left, top);
                var (x2, y2) = Find(right, bottom);
                signs.Add(new(character, Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2)));
            }
            return signs;

            (double X, double Y) Find(double x, double y)
            {
                const int Scale = 100;
                _ = ToDevice(sheet, 0, 0, (int)(width * Scale), (int)(height * Scale), 0, x, y, out var deviceX, out var deviceY);
                return ((double)deviceX / Scale, (double)deviceY / Scale);
            }
        }
        finally
        {
            CloseText(text);
            ClosePage(sheet);
            CloseDocument(document);
            pinned.Free();
        }
    }

    [LibraryImport("pdfium", EntryPoint = "FPDF_LoadMemDocument64")]
    private static partial nint Load(nint content, nuint length, nint password);

    [LibraryImport("pdfium", EntryPoint = "FPDF_CloseDocument")]
    private static partial void CloseDocument(nint document);

    [LibraryImport("pdfium", EntryPoint = "FPDF_LoadPage")]
    private static partial nint LoadPage(nint document, int page);

    [LibraryImport("pdfium", EntryPoint = "FPDF_ClosePage")]
    private static partial void ClosePage(nint page);

    [LibraryImport("pdfium", EntryPoint = "FPDF_GetPageWidth")]
    private static partial double GetWidth(nint page);

    [LibraryImport("pdfium", EntryPoint = "FPDF_GetPageHeight")]
    private static partial double GetHeight(nint page);

    [LibraryImport("pdfium", EntryPoint = "FPDF_PageToDevice")]
    private static partial int ToDevice(
        nint page, int left, int top, int width, int height, int turns, double x, double y, out int deviceX, out int deviceY);

    [LibraryImport("pdfium", EntryPoint = "FPDFText_LoadPage")]
    private static partial nint LoadText(nint page);

    [LibraryImport("pdfium", EntryPoint = "FPDFText_ClosePage")]
    private static partial void CloseText(nint text);

    [LibraryImport("pdfium", EntryPoint = "FPDFText_CountChars")]
    private static partial int Count(nint text);

    [LibraryImport("pdfium", EntryPoint = "FPDFText_GetUnicode")]
    private static partial uint GetCharacter(nint text, int index);

    [LibraryImport("pdfium", EntryPoint = "FPDFText_GetCharBox")]
    private static partial int GetBox(nint text, int index, out double left, out double right, out double bottom, out double top);
}
