namespace PrinterApp.Documents.Tests.Making;

/// <summary>The files of tests/Fixtures/documents, all made here: nothing comes from elsewhere.</summary>
internal static class FixtureSet
{
    public const string Password = "open sesame";

    /// <summary>Set to 1 to write the files again. The references must then be looked at one by one.</summary>
    public const string UpdateVariable = "UPDATE_DOCUMENT_FIXTURES";

    public static IReadOnlyDictionary<string, Func<byte[]>> Files { get; } = new Dictionary<string, Func<byte[]>>
    {
        ["text-embedded.pdf"] = () => TextDocuments.EmbeddedFont(),
        ["text-standard.pdf"] = TextDocuments.StandardFonts,
        ["password.pdf"] = () => TextDocuments.EmbeddedFont(Password),
        ["truncated.pdf"] = () => TextDocuments.EmbeddedFont()[..600],
        ["empty.pdf"] = () => [],
        ["rotated.pdf"] = PageDocuments.Rotated,
        ["crop-box.pdf"] = PageDocuments.OffsetCropBox,
        ["mixed-sizes.pdf"] = PageDocuments.MixedSizes,
        ["no-pages.pdf"] = PageDocuments.NoPages,
        ["absurd-sizes.pdf"] = PageDocuments.AbsurdSizes,
        ["transparency.pdf"] = DrawingDocuments.Transparency,
        ["fine-lines.pdf"] = DrawingDocuments.FineLines,
        ["cmyk.pdf"] = DrawingDocuments.Cmyk,
        ["pictures.pdf"] = DrawingDocuments.Pictures,
        ["form.pdf"] = InteractiveDocuments.FilledForm,
        ["annotations.pdf"] = InteractiveDocuments.Annotations,
        ["layers.pdf"] = InteractiveDocuments.Layers,
        ["hidden-layer.pdf"] = InteractiveDocuments.HiddenLayer,
        ["exif-1.jpg"] = () => ImageDocuments.Oriented(1),
        ["exif-2.jpg"] = () => ImageDocuments.Oriented(2),
        ["exif-3.jpg"] = () => ImageDocuments.Oriented(3),
        ["exif-4.jpg"] = () => ImageDocuments.Oriented(4),
        ["exif-5.jpg"] = () => ImageDocuments.Oriented(5),
        ["exif-6.jpg"] = () => ImageDocuments.Oriented(6),
        ["exif-7.jpg"] = () => ImageDocuments.Oriented(7),
        ["exif-8.jpg"] = () => ImageDocuments.Oriented(8),
        ["cmyk.jpg"] = ImageDocuments.Cmyk,
        ["transparent.png"] = ImageDocuments.Transparent,
        ["16-bits.png"] = ImageDocuments.SixteenBits,
        ["gray.png"] = ImageDocuments.Gray,
        ["one-pixel.png"] = ImageDocuments.OnePixel,
        ["very-long.png"] = ImageDocuments.VeryLong,
        ["fine-rings.png"] = ImageDocuments.FineRings,
        ["adobe-rgb.png"] = ImageDocuments.AdobeRgb,
        ["transparent.webp"] = ImageDocuments.WebP,
        ["200-dpi.bmp"] = ImageDocuments.Bmp,
        ["animated.gif"] = ImageDocuments.Gif,
    };
}
