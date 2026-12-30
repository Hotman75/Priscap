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

    /// <returns>-1 on failure.</returns>
    [LibraryImport(Library, EntryPoint = "FPDF_GetSignatureCount")]
    public static partial int GetSignatureCount(PdfiumDocumentHandle document);

    /// <returns>Belongs to the document: not to be freed.</returns>
    [LibraryImport(Library, EntryPoint = "FPDF_GetSignatureObject")]
    public static partial nint GetSignature(PdfiumDocumentHandle document, int index);

    /// <returns>The size of the signature itself: 0 for a place left to sign.</returns>
    [LibraryImport(Library, EntryPoint = "FPDFSignatureObj_GetContents")]
    public static partial uint GetSignatureContents(nint signature, nint buffer, uint length);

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

    [LibraryImport(Library, EntryPoint = "FPDF_CreateNewDocument")]
    public static partial nint CreateDocument();

    /// <summary>One call for all the pages of a document: what they share is then written once.</summary>
    [LibraryImport(Library, EntryPoint = "FPDF_ImportPagesByIndex")]
    public static partial int ImportPages(PdfiumNewDocumentHandle target, PdfiumDocumentHandle source, int* pages, CULong count, int at);

    [LibraryImport(Library, EntryPoint = "FPDF_MovePages")]
    public static partial int MovePages(PdfiumNewDocumentHandle document, int* pages, CULong count, int to);

    [LibraryImport(Library, EntryPoint = "FPDF_LoadPage")]
    public static partial nint LoadPage(PdfiumNewDocumentHandle document, int index);

    [LibraryImport(Library, EntryPoint = "FPDFPage_New")]
    public static partial nint AddPage(PdfiumNewDocumentHandle document, int index, double width, double height);

    [LibraryImport(Library, EntryPoint = "FPDFPage_GetRotation")]
    public static partial int GetPageTurns(nint page);

    [LibraryImport(Library, EntryPoint = "FPDFPage_SetRotation")]
    public static partial void SetPageTurns(nint page, int turns);

    [LibraryImport(Library, EntryPoint = "FPDFPage_SetCropBox")]
    public static partial void SetCropBox(nint page, float left, float bottom, float right, float top);

    /// <summary>From pixels, for a page drawn on so many of them, to the coordinates written in the file.</summary>
    [LibraryImport(Library, EntryPoint = "FPDF_DeviceToPage")]
    public static partial int ToPage(nint page, int left, int top, int width, int height, int turns, int x, int y, out double pageX, out double pageY);

    [LibraryImport(Library, EntryPoint = "FPDFPageObj_NewImageObj")]
    public static partial nint CreateImage(PdfiumNewDocumentHandle document);

    [LibraryImport(Library, EntryPoint = "FPDFImageObj_LoadJpegFileInline")]
    public static partial int LoadJpeg(nint* pages, int count, nint image, PdfiumFileAccess* jpeg);

    [LibraryImport(Library, EntryPoint = "FPDFImageObj_GetImagePixelSize")]
    public static partial int GetImageSize(nint image, out uint width, out uint height);

    [LibraryImport(Library, EntryPoint = "FPDFImageObj_SetMatrix")]
    public static partial int PlaceImage(nint image, double a, double b, double c, double d, double e, double f);

    [LibraryImport(Library, EntryPoint = "FPDFPageObj_Destroy")]
    public static partial void DestroyObject(nint pageObject);

    /// <summary>The object belongs to the page from then on.</summary>
    [LibraryImport(Library, EntryPoint = "FPDFPage_InsertObject")]
    public static partial void InsertObject(nint page, nint pageObject);

    [LibraryImport(Library, EntryPoint = "FPDFPage_GenerateContent")]
    public static partial int WriteContent(nint page);

    /// <param name="meanings">Which character each code stands for.</param>
    /// <param name="signs">The sign of the font each code leads to, on two bytes.</param>
    [LibraryImport(Library, EntryPoint = "FPDFText_LoadPage")]
    public static partial nint LoadText(PdfiumPageHandle page);

    [LibraryImport(Library, EntryPoint = "FPDFText_ClosePage")]
    public static partial void CloseText(nint text);

    [LibraryImport(Library, EntryPoint = "FPDFText_CountChars")]
    public static partial int CountCharacters(nint text);

    [LibraryImport(Library, EntryPoint = "FPDFText_LoadCidType2Font")]
    public static partial nint LoadFont(
        PdfiumNewDocumentHandle document, byte* font, uint fontLength, [MarshalAs(UnmanagedType.LPUTF8Str)] string meanings, byte* signs, uint signsLength);

    [LibraryImport(Library, EntryPoint = "FPDFFont_Close")]
    public static partial void CloseFont(nint font);

    [LibraryImport(Library, EntryPoint = "FPDFPageObj_CreateTextObj")]
    public static partial nint CreateText(PdfiumNewDocumentHandle document, nint font, float size);

    [LibraryImport(Library, EntryPoint = "FPDFText_SetCharcodes")]
    public static partial int SetTextCodes(nint text, uint* codes, nuint count);

    [LibraryImport(Library, EntryPoint = "FPDFTextObj_SetTextRenderMode")]
    public static partial int SetTextMode(nint text, int mode);

    [LibraryImport(Library, EntryPoint = "FPDFPageObj_Transform")]
    public static partial void TransformObject(nint pageObject, double a, double b, double c, double d, double e, double f);

    [LibraryImport(Library, EntryPoint = "FPDF_SaveAsCopy")]
    public static partial int Save(PdfiumNewDocumentHandle document, PdfiumFileWrite* output, CULong flags);
}
