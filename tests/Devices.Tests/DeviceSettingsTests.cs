using System.Text;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Tests.Tools;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class DeviceSettingsTests : SimulatorTest
{
    private const string Hp = "HP Officejet 5740 series";

    private static readonly string Product = HpSettingsPages.Paths[0], Updates = HpSettingsPages.Paths[1], Online = HpSettingsPages.Paths[2];

    [Fact]
    public async Task An_hp_printer_tells_how_it_is_set()
    {
        var settings = await ReadAsync("hp", Hp);
        Assert.Equal((true, true), (settings.HasAnswered, settings.IsComplete));
        Assert.Equal(
            [
                new(SettingKind.DefaultPaper, SettingSource.Standard) { Text = "na_letter_8.5x11in" },
                new(SettingKind.SoftwareVersion, SettingSource.Standard) { Text = "NPM5CN2022AR" },
                new(SettingKind.Sleep, SettingSource.Maker) { Minutes = 5 },
                new(SettingKind.AutoOff, SettingSource.Maker) { Minutes = 120 },
                new(SettingKind.KeySound, SettingSource.Maker) { Sound = SoundLevel.Soft },
                new(SettingKind.ScreenLanguage, SettingSource.Maker) { Text = "en" },
                new(SettingKind.AdminPassword, SettingSource.Maker) { IsOn = false },
                new(SettingKind.UpdateCheck, SettingSource.Maker) { IsOn = true },
                new(SettingKind.AutomaticUpdates, SettingSource.Maker) { IsOn = true },
                new DeviceSetting(SettingKind.OnlineServices, SettingSource.Maker) { IsOn = true },
            ], settings.Items.Select(s => s with { Choices = [], SoundChoices = [], LanguageChoices = [] }));
        // The only one that the app can change, among what this printer allows.
        Assert.Equal([5, 10, 15], settings.Items.Single(s => s.Choices.Count > 0 && s.Kind == SettingKind.Sleep).Choices);
        Assert.Single(settings.Items, s => s.Choices.Count > 0);
        Assert.Equal([SoundLevel.Off, SoundLevel.Soft, SoundLevel.Medium, SoundLevel.Loud], Assert.Single(settings.Items, s => s.SoundChoices.Count > 0).SoundChoices);
    }

    [Fact]
    public async Task A_printer_of_any_maker_tells_what_the_standard_has()
    {
        var settings = await ReadAsync("printer", "Brother HL-L2350DW");
        Assert.True(settings.IsComplete);
        Assert.Equal("iso_a4_210x297mm", settings.Items.Single(s => s.Kind == SettingKind.DefaultPaper).Text);
        Assert.All(settings.Items, s => Assert.Equal(SettingSource.Standard, s.Source));
    }

    [Fact]
    public async Task A_silent_printer_is_not_one_that_has_no_setting()
    {
        var settings = await new DeviceSettingsReader("nobody.invalid", Hp, []).ReadAsync(Cancel);
        Assert.Equal((false, false, 0), (settings.HasAnswered, settings.IsComplete, settings.Items.Count));
    }

    [Fact]
    public async Task A_scanner_alone_has_nothing_to_tell_and_is_not_silent()
    {
        var settings = await new DeviceSettingsReader("nobody.invalid", "Epson Perfection V39", []).ReadAsync(Cancel);
        Assert.Equal((true, true, 0), (settings.HasAnswered, settings.IsComplete, settings.Items.Count));
    }

    [Fact]
    public async Task A_page_that_fails_does_not_hide_the_next_ones()
    {
        using var printer = new WebPagesStub(path => path == Product ? (500, "") : (200, path == Online ? "<Page><Status>enabled</Status></Page>" : "<Page/>"));
        var settings = await new DeviceSettingsReader(printer.Host, Hp, [new(ServiceType.Escl, printer.Port, "eSCL", DiscoveredService.NoText)]).ReadAsync(Cancel);
        Assert.Equal((true, false), (settings.HasAnswered, settings.IsComplete));
        Assert.Equal(SettingKind.OnlineServices, Assert.Single(settings.Items).Kind);
    }

    [Fact]
    public async Task What_can_be_changed_and_was_not_told_makes_the_reading_incomplete()
    {
        using var printer = new WebPagesStub(path => path switch
        {
            HpConfigPage.Path => (200, "<Page><PowerSaveTimeout>5minutes</PowerSaveTimeout></Page>"),
            HpConfigPage.CapabilitiesPath => (500, ""),
            _ => (200, "<Page/>"),
        });
        var settings = await new DeviceSettingsReader(printer.Host, Hp, [new(ServiceType.Escl, printer.Port, "eSCL", DiscoveredService.NoText)]).ReadAsync(Cancel);
        Assert.Equal((true, false), (settings.HasAnswered, settings.IsComplete));
        Assert.Empty(Assert.Single(settings.Items, s => s.Kind == SettingKind.Sleep).Choices);
    }

    [Theory]
    [InlineData("readWrite", new[] { 5, 10 })]
    [InlineData("readOnly", new int[0])]
    public void Only_a_delay_that_the_printer_lets_change_is_offered(string access, int[] expected) => Assert.Equal(expected, HpSleepPage.Choices(Encoding.UTF8.GetBytes(
        $"<Cap><PowerSaveTimerSupport access=\"{access}\"><PowerSaveTimeout>10minutes</PowerSaveTimeout><PowerSaveTimeout>5minutes</PowerSaveTimeout><PowerSaveTimeout>1hour</PowerSaveTimeout></PowerSaveTimerSupport></Cap>")));

    [Theory]
    [InlineData("readWrite", new[] { SoundLevel.Off, SoundLevel.Loud })]
    [InlineData("readOnly", new SoundLevel[0])]
    public void Only_a_level_that_the_printer_lets_change_is_offered(string access, SoundLevel[] expected) => Assert.Equal(expected, HpKeySoundPage.Choices(Encoding.UTF8.GetBytes(
        $"<Cap><KeyPressVolumeSupport access=\"{access}\"><KeyPressVolume>loud</KeyPressVolume><KeyPressVolume>off</KeyPressVolume><KeyPressVolume>deafening</KeyPressVolume></KeyPressVolumeSupport></Cap>")));

    [Theory]
    [InlineData("readWrite", new[] { "fr", "zh-TW" })]
    [InlineData("readOnly", new string[0])]
    public void Only_the_languages_of_a_printer_that_lets_it_change_are_offered(string access, string[] expected) => Assert.Equal(expected, HpLanguagePage.Choices(Encoding.UTF8.GetBytes(
        $"<Cap><AvailableLanguageSupport access=\"readWrite\"/><DeviceLanguageSupport access=\"{access}\"/><LanguageSupport><Language>fr</Language><Language>zh-TW</Language><Language>fr</Language><Language>no such</Language></LanguageSupport></Cap>"))
        .Select(l => l.ToString()));

    [Fact]
    public void The_free_memory_of_the_printer_is_not_one_of_its_settings()
    {
        Assert.True(HpLanguagePage.IsSameApartFrom(Page("fr", 65969), Page("en", 61204)));
        Assert.True(HpKeySoundPage.IsSameApartFrom(Page("fr", 65969), Page("fr", 61204)));

        static byte[] Page(string language, int memory) => Encoding.UTF8.GetBytes(
            $"<P><AvailableMemory>{memory}</AvailableMemory><DeviceLanguage>{language}</DeviceLanguage><PreferredLanguage>{language}</PreferredLanguage></P>");
    }

    [Theory]
    [InlineData("<P><TimeStamp>2</TimeStamp><DeviceLanguage>en</DeviceLanguage><PreferredLanguage>en</PreferredLanguage><CountryAndRegionName>france</CountryAndRegionName></P>", true)]
    [InlineData("<P><TimeStamp>2</TimeStamp><DeviceLanguage>en</DeviceLanguage><PreferredLanguage>en</PreferredLanguage><CountryAndRegionName>canada</CountryAndRegionName></P>", false)]
    [InlineData("<P><TimeStamp>2</TimeStamp><DeviceLanguage>en</DeviceLanguage><PreferredLanguage>fr</PreferredLanguage><CountryAndRegionName>france</CountryAndRegionName></P>", true)]
    [InlineData("<P><TimeStamp>2</TimeStamp><DeviceLanguage>en</DeviceLanguage><PreferredLanguage>de</PreferredLanguage><CountryAndRegionName>france</CountryAndRegionName></P>", false)]
    public void Anything_else_that_moved_with_the_language_is_noticed(string after, bool isSame) => Assert.Equal(isSame, HpLanguagePage.IsSameApartFrom(
        Encoding.UTF8.GetBytes("<P><TimeStamp>1</TimeStamp><DeviceLanguage>fr</DeviceLanguage><PreferredLanguage>fr</PreferredLanguage><CountryAndRegionName>france</CountryAndRegionName></P>"), Encoding.UTF8.GetBytes(after)));

    [Theory]
    [InlineData("fr")]
    [InlineData("zh-TW")]
    [InlineData("zh-Hant-TW")]
    public void The_code_of_a_language_is_kept_as_written(string text) => Assert.Equal(text, LanguageCode.Read(text)?.ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("FR")]
    [InlineData("fr\n")]
    [InlineData("fr</dd:DeviceLanguage>")]
    public void Anything_else_is_not_the_code_of_a_language(string? text) => Assert.Null(LanguageCode.Read(text));

    [Theory]
    [InlineData("<P><TimeStamp>2</TimeStamp><KeyPressVolume>loud</KeyPressVolume><Delay>5</Delay></P>", true)]
    [InlineData("<P><TimeStamp>2</TimeStamp><KeyPressVolume>loud</KeyPressVolume><Delay>6</Delay></P>", false)]
    public void Another_value_that_moved_with_the_sound_is_noticed(string after, bool isSame) => Assert.Equal(isSame, HpKeySoundPage.IsSameApartFrom(
        Encoding.UTF8.GetBytes("<P><TimeStamp>1</TimeStamp><KeyPressVolume>soft</KeyPressVolume><Delay>5</Delay></P>"), Encoding.UTF8.GetBytes(after)));

    [Theory]
    [InlineData("<P><TimeStamp>2</TimeStamp><PowerSaveTimeout>10minutes</PowerSaveTimeout><Volume>soft</Volume></P>", true)]
    [InlineData("<P><TimeStamp>1</TimeStamp><PowerSaveTimeout>10minutes</PowerSaveTimeout><Volume>loud</Volume></P>", false)]
    [InlineData("<P><TimeStamp>1</TimeStamp><PowerSaveTimeout>10minutes</PowerSaveTimeout></P>", false)]
    [InlineData("<cut", false)]
    public void Another_value_that_moved_with_the_delay_is_noticed(string after, bool isSame) => Assert.Equal(isSame, HpSleepPage.IsSameApartFrom(
        Encoding.UTF8.GetBytes("<P><TimeStamp>1</TimeStamp><PowerSaveTimeout>5minutes</PowerSaveTimeout><Volume>soft</Volume></P>"), Encoding.UTF8.GetBytes(after)));

    [Fact]
    public async Task A_busy_printer_is_not_one_that_has_no_setting()
    {
        // IPP 2.0, "busy", request 1, no attributes.
        using var printer = new WebPagesStub(_ => (200, "\u0002\0\u0005\u0007\0\0\0\u0001\u0003"), "application/ipp");
        var settings = await new DeviceSettingsReader(printer.Host, "Brother HL-L2350DW", [new(ServiceType.Ipp, printer.Port, "ipp/print", DiscoveredService.NoText)]).ReadAsync(Cancel);
        Assert.Equal((true, false, 0), (settings.HasAnswered, settings.IsComplete, settings.Items.Count));
    }

    [Theory]
    [InlineData("10minutes", 10)]
    [InlineData("1hour", 60)]
    [InlineData("8hours", 480)]
    [InlineData("never", 0)]
    [InlineData("0minutes", null)]
    [InlineData("99999999999minutes", null)]
    [InlineData("soon", null)]
    [InlineData("", null)]
    public void A_delay_is_understood_or_left_out(string value, int? minutes) =>
        Assert.Equal(minutes, Read(Product, $"<AutoOffTime>{value}</AutoOffTime>").SingleOrDefault()?.Minutes);

    [Theory]
    [InlineData("<KeyPressVolume>deafening</KeyPressVolume>")]
    [InlineData("<DeviceLanguage>not a code</DeviceLanguage>")]
    [InlineData("<DeviceLanguage>en-USA</DeviceLanguage>")]
    [InlineData("<PasswordStatus>maybe</PasswordStatus>")]
    [InlineData("<PowerSaveTimeout>5minutes</PowerSaveTimeout><PowerSaveTimeout>10minutes</PowerSaveTimeout>")]
    [InlineData("<SerialNumber>CN0000</SerialNumber>")]
    public void A_value_that_is_not_understood_is_left_out(string content) => Assert.Empty(Read(Product, content));

    [Fact]
    public void A_name_counts_only_in_its_own_page()
    {
        Assert.False(Assert.Single(Read(Online, "<Status>disabled</Status>")).IsOn);
        Assert.Empty(Read(Updates, "<Status>disabled</Status>"));
        Assert.Empty(Read(Product, "<Status>disabled</Status>"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Not found")]
    [InlineData("<!DOCTYPE a [<!ENTITY b \"5minutes\">]><a><PowerSaveTimeout>&b;</PowerSaveTimeout></a>")]
    public void What_is_not_the_page_says_nothing(string page) => Assert.Empty(HpSettingsPages.Read(Product, Encoding.UTF8.GetBytes(page)));

    [Theory]
    [InlineData(SettingKind.Sleep, SettingClass.Comfort)]
    [InlineData(SettingKind.AutomaticUpdates, SettingClass.Control)]
    [InlineData(SettingKind.AdminPassword, SettingClass.PageOnly)]
    public void Each_setting_has_its_class(SettingKind kind, SettingClass expected) => Assert.Equal(expected, new DeviceSetting(kind, SettingSource.Maker).Class);

    private static IReadOnlyList<DeviceSetting> Read(string path, string content) => HpSettingsPages.Read(path, Encoding.UTF8.GetBytes($"<Page>{content}</Page>"));

    private async Task<DeviceSettings> ReadAsync(string name, string model)
    {
        var address = Simulator.Devices.Single(d => d.Name == name).Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, _) => { }).RunAsync(Cancel)) found = devices;
        return await new DeviceSettingsReader(address.Host, model, Assert.Single(found).Services).ReadAsync(Cancel);
    }
}
