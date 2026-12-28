using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>FPDF_FILEWRITE, followed by what is ours: PDFium gives back the address of the whole.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PdfiumFileWrite
{
    public int Version;
    public delegate* unmanaged[Cdecl]<PdfiumFileWrite*, byte*, CULong, int> Write;
    public nint Target;
}
