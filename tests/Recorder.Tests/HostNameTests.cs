using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Tests;

/// <summary>The name of a machine often holds the one of its owner, or its MAC address.</summary>
public sealed class HostNameTests
{
    [Theory]
    [InlineData("http://bureau-dupont.local/", "dupont")]
    [InlineData("http://bureau-dupont.local:80/#hId-pgAirPrint", "dupont")]
    [InlineData("https://bureau-dupont/", "dupont")]
    [InlineData("http://printer.dupont.example/page", "dupont")]
    [InlineData("http://dupont:word@bureau.local/", "dupont")]
    [InlineData("http://BRWA4B5C6D7E8F9.local/", "D7E8F9")]
    [InlineData("http://EPSOND7E8F9.local:631/ipp/print", "D7E8F9")]
    [InlineData("BRNA4B5C6D7E8F9.local", "D7E8F9")]
    [InlineData("bureau-dupont.local.", "dupont")]
    public void The_name_of_the_printer_is_replaced(string address, string secret)
    {
        var page = InventedAnswers.Recorded($"<Revision>{address}</Revision>");
        Assert.DoesNotContain(secret, page, StringComparison.OrdinalIgnoreCase);
        Assert.Equal($"<Revision>{address}</Revision>".Length, page.Length);

        var attributes = InventedAnswers.Recorded(("printer-more-info", IppValue.Text(IppTag.Uri, address)));
        Assert.DoesNotContain(secret, attributes["printer-more-info"][0].AsText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_name_alone_is_replaced_too()
    {
        var page = InventedAnswers.Recorded("<a><Revision>http://bureau-dupont.local/</Revision><Revision>on bureau-dupont today</Revision></a>");
        Assert.DoesNotContain("dupont", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://www.w3.org/2001/XMLSchema")]
    [InlineData("http://www.pwg.org/schemas/2010/12/sm")]
    [InlineData("http://www.hp.com/schemas/imaging/con/dictionaries/1.0/")]
    [InlineData("http://127.0.0.1/")]
    public void The_authors_of_the_schemas_are_kept(string address) =>
        Assert.Contains(address, InventedAnswers.Recorded($"<Revision>{address}</Revision>"), StringComparison.Ordinal);

    [Theory]
    [InlineData("http://www.hp.com.dupont.example/")]
    [InlineData("http://dupont-hp.com/")]
    public void A_name_that_looks_like_theirs_is_replaced(string address) =>
        Assert.DoesNotContain("dupont", InventedAnswers.Recorded($"<Revision>{address}</Revision>"), StringComparison.Ordinal);
}
