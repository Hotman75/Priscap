using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf;

/// <summary>Gives PDFium the parts of the file it asks for, so that a large file is never whole in memory.</summary>
internal sealed class PdfSource(Stream content) : IDisposable
{
    private Exception? _failure;

    public long Length { get; } = content.Length;

    /// <summary>PDFium goes on with what it has when a read fails: the page would silently miss a part.</summary>
    public void ThrowIfFailed()
    {
        if (_failure is not null) throw new DocumentException(DocumentError.Unreadable, _failure);
    }

    /// <summary>No exception may cross native code.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe int Read(nint source, CULong position, byte* buffer, CULong size) =>
        ((PdfSource)GCHandle.FromIntPtr(source).Target!).Read((long)position.Value, buffer, size.Value) ? 1 : 0;

    /// <summary>For another use than PDFium. Called inside of the lock of the library, as the stream has one position.</summary>
    /// <exception cref="DocumentException"/>
    public void Read(long position, Span<byte> target)
    {
        try
        {
            content.Position = position;
            content.ReadExactly(target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentException(DocumentError.Unreadable, e);
        }
    }

    public void Dispose() => content.Dispose();

    private unsafe bool Read(long position, byte* buffer, nuint size)
    {
#pragma warning disable CA1031 // The stream may come from anywhere, and its exception is given back later.
        try
        {
            content.Position = position;
            content.ReadExactly(new Span<byte>(buffer, checked((int)size)));
            return true;
        }
        catch (Exception e)
        {
            _failure ??= e;
            return false;
        }
#pragma warning restore CA1031
    }
}
