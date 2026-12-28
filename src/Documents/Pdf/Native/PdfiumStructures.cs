using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>FPDF_LIBRARY_CONFIG, up to version 2.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PdfiumConfig
{
    public int Version;
    public nint FontPaths;
    public nint Isolate;
    public uint EmbedderSlot;
}

/// <summary>FPDF_FILEACCESS.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PdfiumFileAccess
{
    public CULong Length;
    public delegate* unmanaged[Cdecl]<nint, CULong, byte*, CULong, int> Read;
    public nint Source;
}

/// <summary>FS_SIZEF.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PdfiumSize
{
    public float Width;
    public float Height;
}

/// <summary>FS_MATRIX.</summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct PdfiumMatrix(float A, float B, float C, float D, float E, float F);

/// <summary>FS_RECTF.</summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct PdfiumRectangle(float Left, float Top, float Right, float Bottom);

/// <summary>IFSDK_PAUSE.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PdfiumPause
{
    public int Version;
    public delegate* unmanaged[Cdecl]<PdfiumPause*, int> NeedToPauseNow;
    public nint User;
}
