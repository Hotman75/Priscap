using System.Globalization;
using System.Xml.Linq;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class SvgFileTests : ExportTest
{
    [Fact]
    public void A_drawing_has_the_size_of_the_page_and_holds_its_picture()
    {
        using var work = Scan(1);
        using var document = work.Open();
        using var file = new MemoryStream();
        using var picture = new MemoryStream();
        PictureExporter.WriteSvg(document, 0, file, Token);
        PictureExporter.WriteJpeg(document, 0, picture, Token);

        file.Position = 0;
        var root = XElement.Load(file);
        var size = document.GetPageSize(0);
        Assert.Equal(size.Width, double.Parse(((string)root.Attribute("width")!).Replace("pt", "", StringComparison.Ordinal), CultureInfo.InvariantCulture), 2);
        var link = (string)root.Elements().Single().Attribute(XName.Get("href", "http://www.w3.org/1999/xlink"))!;
        Assert.StartsWith("data:image/jpeg;base64,", link, StringComparison.Ordinal);
        Assert.Equal(picture.ToArray(), Convert.FromBase64String(link[(link.IndexOf(',', StringComparison.Ordinal) + 1)..]));
    }
}
