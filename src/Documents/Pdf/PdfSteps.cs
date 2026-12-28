using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf;

/// <summary>
/// Draws by short steps. A map can take a minute: between two steps the other documents are served, and the
/// drawing can be canceled.
/// </summary>
internal static unsafe class PdfSteps
{
    private static readonly long StepTicks = Stopwatch.Frequency / 50;

    /// <summary>Called outside of the lock of the library, with <see cref="PdfiumPageHandle.Drawing"/> held.</summary>
    /// <returns>False when PDFium gave up.</returns>
    public static bool Draw(PdfiumPageHandle page, byte* pixels, int width, int height, PdfPlacement at, int flags, CancellationToken cancellation)
    {
        long end = 0;
        var pause = new PdfiumPause { Version = 1, NeedToPauseNow = &IsStepOver, User = (nint)(&end) };
        nint bitmap;
        int status;
        using (PdfiumLibrary.Enter())
        {
            bitmap = PdfRenderer.CreateBitmap(pixels, width, height);
            end = Stopwatch.GetTimestamp() + StepTicks;
            status = Pdfium.StartRendering(bitmap, page, at.Left, at.Top, at.Width, at.Height, at.Turns, flags, &pause);
        }
        try
        {
            while (status == PdfiumConstants.RenderToBeContinued)
            {
                cancellation.ThrowIfCancellationRequested();
                using (PdfiumLibrary.Enter())
                {
                    end = Stopwatch.GetTimestamp() + StepTicks;
                    status = Pdfium.ContinueRendering(page, &pause);
                }
            }
            return status == PdfiumConstants.RenderDone;
        }
        finally
        {
            using (PdfiumLibrary.Enter())
            {
                Pdfium.EndRendering(page);
                Pdfium.DestroyBitmap(bitmap);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IsStepOver(PdfiumPause* pause) => Stopwatch.GetTimestamp() >= *(long*)pause->User ? 1 : 0;
}
