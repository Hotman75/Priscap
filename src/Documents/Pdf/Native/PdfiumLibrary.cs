namespace PrinterApp.Documents.Pdf.Native;

internal static class PdfiumLibrary
{
    private static readonly Lock Gate = new();

#pragma warning disable CA1810 // The library must be started before the first call, not at some earlier time.
    static PdfiumLibrary() => Pdfium.InitLibrary(new PdfiumConfig { Version = 2 });
#pragma warning restore CA1810

    /// <summary>One thread of the process at a time.</summary>
    public static Lock.Scope Enter() => Gate.EnterScope();
}
