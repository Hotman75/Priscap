namespace PrinterApp.Documents.Pdf.Native;

internal static class PdfiumConstants
{
    public const uint ErrorPassword = 4;
    public const uint ErrorSecurity = 5;

    /// <summary>4 bytes per pixel: blue, green, red, unused.</summary>
    public const int BitmapBgrx = 3;

    public const int RenderAnnotations = 0x01;
    public const int RenderForPrinting = 0x800;

    public const int RenderToBeContinued = 1;
    public const int RenderDone = 2;

    public const int AnnotationWidget = 20;

    /// <summary>Neither filled nor outlined.</summary>
    public const int TextInvisible = 3;

    /// <summary>The whole file, and not what was added to another one.</summary>
    public const uint SaveWhole = 2;
}
