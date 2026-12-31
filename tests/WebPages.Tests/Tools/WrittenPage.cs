using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PrinterApp.WebPages.Tests.Tools;

/// <summary>A file that was written, read again as a browser would.</summary>
internal sealed partial class WrittenPage
{
    private readonly Dictionary<string, Dictionary<string, string>> _classes = [];

    public WrittenPage(params DrawnPage[] pages)
        : this(new ThreeReadings(), pages)
    {
    }

    public WrittenPage(ThreeReadings reader, params DrawnPage[] pages)
    {
        using var document = new DrawnDocument(pages);
        var file = new MemoryStream();
        WebPageExporter.Write(document, [.. pages.Select(p => p.Words)], reader, "en", new("A <title> & more", "en"), file, cancellation: TestContext.Current.CancellationToken);
        Assert.True(file.CanWrite);
        Html = Encoding.UTF8.GetString(file.ToArray());
        Root = XDocument.Parse(Html).Root!;
        foreach (Match rule in Rule().Matches(Root.Descendants("style").Single().Value))
        {
            _classes[rule.Groups[1].Value] = rule.Groups[2].Value.Split(';').Select(s => s.Split(':', 2)).ToDictionary(s => s[0], s => s[1]);
        }
    }

    public string Html { get; }

    public XElement Root { get; }

    public IReadOnlyList<XElement> All(string name) => [.. Root.Descendants(name)];

    public XElement One(string name) => Assert.Single(Root.Descendants(name));

    /// <summary>The element that holds that text, and nothing else.</summary>
    public XElement With(string text) => Assert.Single(Root.Element("body")!.Descendants(), e => !e.HasElements && e.Value == text);

    /// <returns>Null when the element has no such style.</returns>
    public string? Style(XElement element, string name) =>
        element.Attribute("class") is { } c && _classes.TryGetValue(c.Value, out var styles) ? styles.GetValueOrDefault(name) : null;

    /// <summary>A style that is written in pixels.</summary>
    public double Size(XElement element, string name) => double.Parse(Style(element, name)!.Replace("px", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    public static string? Attribute(XElement element, string name) => element.Attribute(name)?.Value;

    [GeneratedRegex(@"^\.([a-z0-9-]+)\{(.*)\}$", RegexOptions.Multiline)]
    private static partial Regex Rule();
}
