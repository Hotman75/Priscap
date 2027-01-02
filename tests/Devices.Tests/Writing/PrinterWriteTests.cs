using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Settings;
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

    [Fact]
    public void The_delay_before_sleep_is_what_the_real_printer_took_to_the_byte()
    {
        var write = PrinterWrite.SleepAfter(10);
        Assert.Equal(File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.sleep-request.xml")), write.Body.ToArray());
        Assert.Equal((PrinterWriteKind.Sleep, 10), (write.Kind, write.Minutes));
    }

    private static LanguageCode English => LanguageCode.Read("en")!.Value;

    [Fact]
    public void The_language_is_what_the_real_printer_took_to_the_byte()
    {
        var write = PrinterWrite.ScreenLanguageTo(English);
        Assert.Equal(File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.language-request.xml")), write.Body.ToArray());
        Assert.Equal((PrinterWriteKind.ScreenLanguage, English, null), (write.Kind, write.Language, write.Sound));
        Assert.Throws<ArgumentException>(() => PrinterWrite.ScreenLanguageTo(default));
    }

    [Fact]
    public void The_sound_of_the_keys_is_what_the_real_printer_took_to_the_byte()
    {
        var write = PrinterWrite.KeySoundAt(SoundLevel.Medium);
        Assert.Equal(File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.key-sound-request.xml")), write.Body.ToArray());
        Assert.Equal((PrinterWriteKind.KeySound, SoundLevel.Medium, null), (write.Kind, write.Sound, write.Minutes));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrinterWrite.KeySoundAt((SoundLevel)9));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1000)]
    public void A_delay_that_no_printer_offers_has_no_form(int minutes) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PrinterWrite.SleepAfter(minutes));

    [Fact]
    public void No_form_touches_what_the_app_never_changes() =>
        Assert.All([PrinterWrite.ContinueWithCartridge("CMY"), PrinterWrite.SleepAfter(5), PrinterWrite.KeySoundAt(SoundLevel.Off), PrinterWrite.ScreenLanguageTo(English)], w => Assert.False(ForbiddenWrites.Concerns(w.Path, w.Body)));

    [Theory]
    [InlineData("/DevMgmt/ProductConfigDyn.xml", "<dd:Password>new</dd:Password>")]
    [InlineData("/DevMgmt/ProductConfigDyn.xml", "<dd:CountryAndRegionName>x</dd:CountryAndRegionName>")]
    [InlineData("/DevMgmt/NetAppsDyn.xml", "<io:SSID>x</io:SSID>")]
    [InlineData("/FirmwareUpdate/Config.xml", "<a/>")]
    [InlineData("/DevMgmt/InternalPrintDyn.xml", "<a>factoryReset</a>")]
    public void What_the_app_never_changes_is_known(string path, string body) =>
        Assert.True(ForbiddenWrites.Concerns(path, System.Text.Encoding.UTF8.GetBytes(body)));

    private static byte[] Changed(string name, string from, string to)
    {
        var page = System.Text.Encoding.UTF8.GetString(Page(name));
        Assert.Contains(from, page, StringComparison.Ordinal);
        return System.Text.Encoding.UTF8.GetBytes(page.Replace(from, to, StringComparison.Ordinal));
    }

    private static byte[] Page(string name) =>
        File.ReadAllBytes(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm", $"ConsumableConfigDyn.{name}.xml"));
}
