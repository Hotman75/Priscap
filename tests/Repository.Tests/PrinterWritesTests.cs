using System.Text.RegularExpressions;
using PrinterApp.Tests;

namespace PrinterApp.Repository.Tests;

public partial class PrinterWritesTests
{
    /// <summary>The guard, then the two protocols that carry the pages of the user.</summary>
    private static readonly string[] Allowed =
        ["src/Devices/Writing/PrinterWriter.cs", "src/Ipp/Client/IppTransport.cs", "src/Scanning/Escl/EsclTransport.cs"];

    [Fact]
    public void Nothing_is_sent_to_a_printer_besides_the_guard()
    {
        var senders = SourceTree.Files().Where(f => f.StartsWith("src/", StringComparison.Ordinal) && f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f => Sending().IsMatch(File.ReadAllText(Path.Combine(SourceTree.Root, f)))).Order(StringComparer.Ordinal);
        Assert.Equal(Allowed.Order(StringComparer.Ordinal), senders);
    }

    [GeneratedRegex(@"HttpMethod\.(?!Get\b|Head\b)\w+|new HttpMethod\(|\b(Put|Post|Patch|Delete)(AsJson)?Async\(|\bWebRequest\b|\bWebClient\b|\bSetRequest|\bSet(Printer|Job)Attributes\b")]
    private static partial Regex Sending();
}
