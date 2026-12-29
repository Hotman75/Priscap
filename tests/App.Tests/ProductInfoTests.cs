using System.Xml.Linq;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public class ProductInfoTests
{
    [Fact]
    public void The_identity_comes_from_the_build_settings()
    {
        var settings = XDocument.Load(Path.Combine(SourceTree.Root, "build", "Product.props"));
        string Value(string name) => settings.Descendants(name).Single().Value;
        Assert.Equal(
            new ProductInfo(Value("ProductName"), Value("ProductFileName"), Value("ProductVersion"), Value("ProductRepository"), Value("ProductUpdates"), Value("ProductUpdateKey")),
            ProductInfo.Current);
    }
}
