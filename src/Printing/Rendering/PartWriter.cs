using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Rendering;

/// <summary>Writes the file of one job.</summary>
internal sealed class PartWriter(PrintSource source, PrintRecipe recipe)
{
    private readonly SheetFormat _format = source.Plan.Format;

    /// <param name="sideDone">Told after each side.</param>
    public void Write(PrintPart part, Stream output, Action sideDone, CancellationToken cancellation)
    {
        switch (recipe.Format)
        {
            case PrintFormat.PwgRaster:
                var pwg = new PwgRasterWriter(output, part.Sides.Count);
                WriteSides(part, pwg, back => pwg.BeginPage(PwgHeader(back)), sideDone, cancellation);
                break;
            case PrintFormat.AppleRaster:
                var urf = new UrfWriter(output, part.Sides.Count);
                WriteSides(part, urf, _ => urf.BeginPage(UrfHeader()), sideDone, cancellation);
                break;
            default:
                WriteJpeg(part, output, cancellation);
                sideDone();
                break;
        }
    }

    private void WriteSides(PrintPart part, RasterWriter output, Action<PageTransform> begin, Action sideDone, CancellationToken cancellation)
    {
        var sides = new SideWriter(source.Document, _format, recipe);
        for (var i = 0; i < part.Sides.Count; i++)
        {
            var isBack = recipe.Settings.Sides != Sides.OneSided && i % 2 == 1;
            var transform = PageTransform.For(recipe.Settings.Sides, recipe.SheetBack, isBack);
            begin(transform);
            sides.Write(output, part.Sides[i], transform, cancellation);
            output.EndPage();
            sideDone();
        }
        output.Finish();
    }

    private void WriteJpeg(PrintPart part, Stream output, CancellationToken cancellation)
    {
        var pixels = recipe.Color.IsGray ? PixelFormat.Gray8 : PixelFormat.Rgb24;
        var image = new SideDrawer(source.Document, _format, part.Sides[0]!, recipe.InkSaving).Draw(recipe.Resolution, pixels, cancellation);
        JpegEncoder.Encode(image, new(recipe.Resolution, Content: recipe.Settings.Paper.IsPhotographic ? JpegContent.Photo : JpegContent.Text), output);
    }

    private PwgPageHeader PwgHeader(PageTransform transform)
    {
        var (width, height) = _format.PixelsAt(recipe.Resolution);
        return new()
        {
            Width = width,
            Height = height,
            ColorSpace = Colors,
            Sides = recipe.Settings.Sides,
            Quality = Quality,
            HorizontalResolution = recipe.Resolution,
            VerticalResolution = recipe.Resolution,
            PageWidth = (int)Math.Round(_format.Width),
            PageHeight = (int)Math.Round(_format.Height),
            MediaType = MediaType,
            Transform = transform,
        };
    }

    private UrfPageHeader UrfHeader()
    {
        var (width, height) = _format.PixelsAt(recipe.Resolution);
        return new()
        {
            Width = width,
            Height = height,
            ColorSpace = Colors,
            Sides = recipe.Settings.Sides,
            Quality = Quality,
            MediaType = MediaType,
            Resolution = recipe.Resolution,
        };
    }

    private RasterColorSpace Colors => recipe.SendsColorPixels ? RasterColorSpace.Srgb : RasterColorSpace.Sgray;

    private string MediaType => recipe.Color.NamesPaperType ? recipe.Settings.Paper.Type : "";

    private RasterQuality Quality => recipe.Settings.Quality switch
    {
        PrintQuality.Draft => RasterQuality.Draft,
        PrintQuality.High => RasterQuality.High,
        _ => RasterQuality.Normal,
    };
}
