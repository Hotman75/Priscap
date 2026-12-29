using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Writing;
using PrinterApp.Tests;

namespace PrinterApp.Devices.Tests.Writing;

public class PrinterWriteTests
{
    [Fact]
    public void It_is_what_the_real_printer_took_to_the_byte() =>
        Assert.Equal(Page("acknowledge-request"), PrinterWrite.ContinueWithCartridge("CMY").Body.ToArray());

    [Theory]
    [InlineData("")]
    [InlineData("CMYKC")]
    [InlineData("CC")]
    [InlineData("cmy")]
    [InlineData("K</ConsumableLabelCode>")]
    public void Nothing_else_than_a_cartridge_can_be_named(string label) =>
        Assert.Throws<ArgumentException>(() => PrinterWrite.ContinueWithCartridge(label));

    [Fact]
    public void Only_the_cartridge_that_the_printer_offers_is_waiting()
    {
        Assert.Equal(["CMY"], HpCartridgesPage.Waiting(Page("ink-very-low")));
        Assert.Empty(HpCartridgesPage.Waiting(Page("ink-acknowledged")));
        Assert.Empty(HpCartridgesPage.Waiting("<not xml"u8.ToArray()));
        // Almost empty, without an offer to go on: a printer that refuses is not forced.
        Assert.Empty(HpCartridgesPage.Waiting(Changed("ink-very-low", ">continue<", ">none<")));
    }

    [Fact]
    public void On_the_real_printer_nothing_else_had_moved()
    {
        Assert.True(HpCartridgesPage.IsSameApartFrom("CMY", Page("ink-very-low"), Page("ink-acknowledged")));
        Assert.False(HpCartridgesPage.IsSameApartFrom("K", Page("ink-very-low"), Page("ink-acknowledged")));
        var other = Changed("ink-acknowledged", "MeasuredQuantityState>veryLow<", "MeasuredQuantityState>low<");
        Assert.False(HpCartridgesPage.IsSameApartFrom("CMY", Page("ink-very-low"), other));
    }

    private static byte[] Changed(string name, string from, string to)
    {
        var page = System.Text.Encoding.UTF8.GetString(Page(name));
        Assert.Contains(from, page, StringComparison.Ordinal);
        return System.Text.Encoding.UTF8.GetBytes(page.Replace(from, to, StringComparison.Ordinal));
    }

    private static byte[] Page(string name) =>
        File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm", $"ConsumableConfigDyn.{name}.xml"));
}
