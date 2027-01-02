using System.Text;
using System.Text.RegularExpressions;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Status;
using PrinterApp.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class SupplyReferenceTests
{
    private int _numbered;

    [Theory]
    [InlineData("Black Toner Cartridge TN-2420", "TN-2420")]
    [InlineData("Black Cartridge HP CF217A", "CF217A")]
    [InlineData("Canon PG-545XL Black", "PG-545XL")]
    [InlineData("Black Toner MLT-D111S", "MLT-D111S")]
    [InlineData("Cyan Toner (106R03480)", "106R03480")]
    [InlineData("T0711", "T0711")]
    [InlineData("Canon CLI-581XXL C", "CLI-581XXL")]
    [InlineData("TN-247BK", "TN-247BK")]
    [InlineData("W2030A Black", "W2030A")]
    [InlineData("Toner TK-1150", "TK-1150")]
    [InlineData("Drum Unit DR-243CL", "DR-243CL")]
    [InlineData("DR-2400", "DR-2400")]
    public void The_reference_is_taken_from_the_name(string name, string expected) => Assert.Equal(expected, SupplyReference.InName(name));

    [Theory]
    [InlineData("")]
    [InlineData("Black")]
    [InlineData("Drum Unit")]
    [InlineData("DR-12")]
    [InlineData("Cartridge 1")]
    [InlineData("Black ink 100ml")]
    [InlineData("Slot10")]
    [InlineData("black ink 62")]
    [InlineData("TN-2410 or TN-2420")]
    [InlineData("TN-2420/2410")]
    [InlineData("Black Toner for MFC-L2710DW")]
    [InlineData("HP LaserJet M404 Black Toner")]
    [InlineData("Xerox C405 Cyan Toner")]
    [InlineData("Ricoh Toner SP C250E")]
    [InlineData("Black Ink WF-2850")]
    [InlineData("DesignJet T120 Black")]
    public void Nothing_is_guessed(string name) => Assert.Null(SupplyReference.InName(name));

    [Fact]
    public void A_name_that_was_cut_is_not_trusted_at_its_end()
    {
        Assert.Null(SupplyReference.InName(new string('x', 72) + " CF217AB"[..8]));
        Assert.Equal("CF217A", SupplyReference.InName("CF217A " + new string('x', 73)));
    }

    [Fact]
    public void Each_cartridge_keeps_its_own_number_and_its_own_subscription()
    {
        var page = Encoding.UTF8.GetString(Recorded());
        page = Regex.Replace(page, "SelectibilityNumber>62<", _ => "SelectibilityNumber>" + (62 + _numbered++) + "<");
        var last = page.LastIndexOf("IsSubscription>false<", StringComparison.Ordinal);
        page = page[..last] + "IsSubscription>true<" + page[(last + "IsSubscription>false<".Length)..];
        var labels = Regex.Matches(page, "ConsumableLabelCode>([CMYK]+)<").Select(m => m.Groups[1].Value).ToList();

        var references = HpCartridgeReferences.In(Encoding.UTF8.GetBytes(page));
        Assert.Equal(["HP 62", "HP 63"], references.Select(r => r.Reference));
        Assert.Equal([false, true], references.Select(r => r.IsSubscribed));
        Assert.Equal(labels.Select(l => l.Length), references.Select(r => r.Colors.Count));
        Assert.Equal([1, 3], labels.Select(l => l.Length).Order());
    }

    [Fact]
    public void An_HP_printer_gives_the_number_of_each_cartridge()
    {
        var references = HpCartridgeReferences.In(Recorded());
        Assert.Equal(["HP 62", "HP 62"], references.Select(r => r.Reference));
        Assert.Single(references, r => r.IsFor(["#ffff00", "#00ffff", "#ff00ff"]));
        Assert.Single(references, r => r.IsFor(["#000000"]));
        Assert.DoesNotContain(references, r => r.IsFor([]) || r.IsFor(["#00FFFF"]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("000")]
    [InlineData("see the label")]
    public void A_number_that_is_not_one_is_not_told(string number)
    {
        var page = Encoding.UTF8.GetString(Recorded()).Replace("SelectibilityNumber>62<", $"SelectibilityNumber>{number}<", StringComparison.Ordinal);
        Assert.All(HpCartridgeReferences.In(Encoding.UTF8.GetBytes(page)), r => Assert.Null(r.Reference));
    }

    private static byte[] Recorded() => File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ConsumableConfigDyn.xml"));
}
