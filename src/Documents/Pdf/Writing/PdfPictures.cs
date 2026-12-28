using System.Runtime.InteropServices;
using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Images;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>Pages wholly covered by a picture. Everything is called inside of the lock of the library.</summary>
internal static class PdfPictures
{
    /// <summary>The picture of a file, its pixels being left as they are: the page tells how to turn them.</summary>
    public static void Add(PdfiumNewDocumentHandle document, int at, ImageDocument image, StoredJpeg jpeg, int turns)
    {
        var size = image.GetPageSize(0);
        if (turns % 2 != 0) size = new(size.Height, size.Width);
        Add(document, at, size, jpeg.Content, image.FromStored.Then(Turn(turns)));
    }

    /// <param name="toSeen">From the picture as it is stored to the page as it is seen, both one unit wide and high.</param>
    public static unsafe void Add(PdfiumNewDocumentHandle document, int at, PageSize size, byte[] jpeg, Affine toSeen)
    {
        var page = Pdfium.AddPage(document, at, size.Width, size.Height);
        if (page == 0) throw new DocumentException(DocumentError.TooLarge);
        try
        {
            var image = Pdfium.CreateImage(document);
            if (image == 0) throw new DocumentException(DocumentError.TooLarge);
            if (!Load(image, jpeg))
            {
                Pdfium.DestroyObject(image);
                throw new DocumentException(DocumentError.Damaged);
            }
            // A PDF counts upwards, for the picture as for the page.
            var m = new Affine(1, 0, 0, -1, 0, 1).Then(toSeen).Then(new(size.Width, 0, 0, -size.Height, 0, size.Height));
            _ = Pdfium.PlaceImage(image, m.A, m.B, m.C, m.D, m.E, m.F);
            Pdfium.InsertObject(page, image);
            if (Pdfium.WriteContent(page) == 0) throw new DocumentException(DocumentError.TooLarge);
        }
        finally
        {
            Pdfium.ClosePage(page);
        }
    }

    private static unsafe bool Load(nint image, byte[] jpeg)
    {
        using var source = new PdfSource(new MemoryStream(jpeg, writable: false));
        var handle = GCHandle.Alloc(source);
        try
        {
            // Read at once, and copied as it is.
            var access = new PdfiumFileAccess { Length = new((nuint)source.Length), Read = &PdfSource.Read, Source = GCHandle.ToIntPtr(handle) };
            return Pdfium.LoadJpeg(null, 0, image, &access) != 0
                // It says yes to anything.
                && Pdfium.GetImageSize(image, out var width, out var height) != 0 && width > 0 && height > 0;
        }
        finally
        {
            handle.Free();
        }
    }

    private static Affine Turn(int turns) => turns switch
    {
        1 => new(0, 1, -1, 0, 1, 0),
        2 => new(-1, 0, 0, -1, 1, 1),
        3 => new(0, -1, 1, 0, 0, 1),
        _ => new(1, 0, 0, 1, 0, 0),
    };
}
