using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>Gives to a stream what PDFium writes.</summary>
internal sealed class PdfOutput(Stream output, CancellationToken cancellation)
{
    private Exception? _failure;

    /// <summary>Called inside of the lock of the library.</summary>
    public static unsafe void Save(PdfiumNewDocumentHandle document, Stream output, CancellationToken cancellation)
    {
        var target = new PdfOutput(output, cancellation);
        var handle = GCHandle.Alloc(target);
        try
        {
            var access = new PdfiumFileWrite { Version = 1, Write = &Write, Target = GCHandle.ToIntPtr(handle) };
            var isSaved = Pdfium.Save(document, &access, new(PdfiumConstants.SaveWhole)) != 0;
            if (target._failure is { } failure) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            if (!isSaved) throw new DocumentException(DocumentError.Damaged);
        }
        finally
        {
            handle.Free();
        }
    }

    /// <summary>No exception may cross native code.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int Write(PdfiumFileWrite* self, byte* data, CULong size) =>
        ((PdfOutput)GCHandle.FromIntPtr(self->Target).Target!).Write(data, size.Value) ? 1 : 0;

    private unsafe bool Write(byte* data, nuint size)
    {
        if (_failure is not null) return false;
#pragma warning disable CA1031 // The stream may be anything, and its exception is thrown again later.
        try
        {
            cancellation.ThrowIfCancellationRequested();
            output.Write(new ReadOnlySpan<byte>(data, checked((int)size)));
            return true;
        }
        catch (Exception e)
        {
            _failure = e;
            return false;
        }
#pragma warning restore CA1031
    }
}
