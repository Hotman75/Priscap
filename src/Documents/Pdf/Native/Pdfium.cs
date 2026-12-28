using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>
/// The few PDFium functions in use. None is safe to call from two threads at once, whatever the document:
/// every call is made inside of <see cref="PdfiumLibrary.Enter"/>.
/// </summary>
/// <remarks>
/// The form filling module is left out on purpose: it is what runs the actions of a document. The package
/// itself is built without V8 nor XFA.
/// </remarks>
internal static unsafe partial class Pdfium
{
    private const string Library = "pdfium";

    [LibraryImport(Library, EntryPoint = "FPDF_InitLibraryWithConfig")]
    public static partial void InitLibrary(in PdfiumConfig config);

    [LibraryImport(Library, EntryPoint = "FPDF_GetLastError")]
    public static partial CULong GetLastError();

    [LibraryImport(Library, EntryPoint = "FPDF_LoadCustomDocument")]
    public static partial nint LoadCustomDocument(in PdfiumFileAccess access, byte* password);

    [LibraryImport(Library, EntryPoint = "FPDF_CloseDocument")]
    public static partial void CloseDocument(nint document);

    [LibraryImport(Library, EntryPoint = "FPDF_GetPageCount")]
    public static partial int GetPageCount(PdfiumDocumentHandle document);

    [LibraryImport(Library, EntryPoint = "FPDF_GetPageSizeByIndexF")]
    public static partial int GetPageSize(PdfiumDocumentHandle document, int index, out PdfiumSize size);

    [LibraryImport(Library, EntryPoint = "FPDF_LoadPage")]
    public static partial nint LoadPage(PdfiumDocumentHandle document, int index);

    [LibraryImport(Library, EntryPoint = "FPDF_ClosePage")]
    public static partial void ClosePage(nint page);

    [LibraryImport(Library, EntryPoint = "FPDFBitmap_CreateEx")]
    public static partial nint CreateBitmap(int width, int height, int format, byte* pixels, int stride);

    [LibraryImport(Library, EntryPoint = "FPDFBitmap_Destroy")]
    public static partial void DestroyBitmap(nint bitmap);

    [LibraryImport(Library, EntryPoint = "FPDF_RenderPageBitmapWithMatrix")]
    public static partial void RenderPage(nint bitmap, PdfiumPageHandle page, in PdfiumMatrix matrix, in PdfiumRectangle clip, int flags);

    [LibraryImport(Library, EntryPoint = "FPDF_RenderPageBitmap_Start")]
    public static partial int StartRendering(
        nint bitmap, PdfiumPageHandle page, int left, int top, int width, int height, int turns, int flags, PdfiumPause* pause);

    [LibraryImport(Library, EntryPoint = "FPDF_RenderPage_Continue")]
    public static partial int ContinueRendering(PdfiumPageHandle page, PdfiumPause* pause);

    [LibraryImport(Library, EntryPoint = "FPDF_RenderPage_Close")]
    public static partial void EndRendering(PdfiumPageHandle page);

    [LibraryImport(Library, EntryPoint = "FPDFPage_GetAnnotCount")]
    public static partial int GetAnnotationCount(PdfiumPageHandle page);

    [LibraryImport(Library, EntryPoint = "FPDFPage_GetAnnot")]
    public static partial nint GetAnnotation(PdfiumPageHandle page, int index);

    [LibraryImport(Library, EntryPoint = "FPDFPage_CloseAnnot")]
    public static partial void CloseAnnotation(nint annotation);

    [LibraryImport(Library, EntryPoint = "FPDFAnnot_GetSubtype")]
    public static partial int GetAnnotationKind(nint annotation);

    [LibraryImport(Library, EntryPoint = "FPDFAnnot_SetStringValue")]
    public static partial int SetAnnotationText(
        nint annotation, [MarshalAs(UnmanagedType.LPUTF8Str)] string key, [MarshalAs(UnmanagedType.LPWStr)] string value);
}
