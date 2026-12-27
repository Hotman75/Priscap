using System.Text;
using System.Xml.Linq;
using PrinterApp.Tests;

namespace PrinterApp.Repository.Tests;

public class ProductNameTests
{
    private const string NameFile = "build/Product.props";

    // Texts for people may name the product.
    private static readonly string[] Allowed =
        [NameFile, "README.md", "LICENSE", "CHANGELOG.md", "CONTRIBUTING.md", "SECURITY.md", "THIRD-PARTY-NOTICES.md"];

    [Fact]
    public void The_product_is_named_in_one_place_only()
    {
        var name = XDocument.Load(Path.Combine(SourceTree.Root, NameFile)).Descendants("ProductName").Single().Value;
        var files = SourceTree.Files();
        Assert.Contains(NameFile, files);

        var offenders = files
            .Where(f => !Allowed.Contains(f) && !f.StartsWith("docs/", StringComparison.Ordinal))
            .Where(f => f.Contains(name, StringComparison.OrdinalIgnoreCase)
                || File.ReadAllText(Path.Combine(SourceTree.Root, f), Encoding.Latin1)
                    .Contains(name, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(offenders);
    }
}
