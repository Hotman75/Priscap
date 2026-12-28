using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf;

internal static class PdfLoader
{
    public static unsafe PdfiumDocumentHandle Load(PdfSource source, string? password)
    {
        if (source.Length > DocumentLimits.PdfBytes) throw new DocumentException(DocumentError.TooLarge);
        var sourceHandle = GCHandle.Alloc(source);
        password ??= "";
        var secret = new byte[Encoding.UTF8.GetByteCount(password) + 1];
        Encoding.UTF8.GetBytes(password, secret);
        try
        {
            var access = new PdfiumFileAccess { Length = new((nuint)source.Length), Read = &PdfSource.Read, Source = GCHandle.ToIntPtr(sourceHandle) };
            using (PdfiumLibrary.Enter())
            {
                fixed (byte* text = secret)
                {
                    var document = Pdfium.LoadCustomDocument(access, text);
                    if (document != 0) return new PdfiumDocumentHandle(document, source, sourceHandle);
                }
                source.ThrowIfFailed();
                throw new DocumentException(Cause((uint)Pdfium.GetLastError().Value, password.Length == 0));
            }
        }
        catch
        {
            sourceHandle.Free();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static DocumentError Cause(uint code, bool withoutPassword) => code switch
    {
        PdfiumConstants.ErrorPassword => withoutPassword ? DocumentError.PasswordRequired : DocumentError.WrongPassword,
        PdfiumConstants.ErrorSecurity => DocumentError.UnsupportedFormat,
        _ => DocumentError.Damaged,
    };
}
