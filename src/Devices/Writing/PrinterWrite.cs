using System.Globalization;
using System.Text;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Settings;

namespace PrinterApp.Devices.Writing;

/// <summary>
/// One change that may be sent to a printer. The list is closed: only the forms made here exist, each one was
/// recorded on a real printer, and each one holds the single value to change, never a whole page of settings.
/// </summary>
internal sealed class PrinterWrite
{
    /// <summary>In minutes: more than any printer offers.</summary>
    private const int LongestSleep = 999;

    public PrinterWriteKind Kind { get; }

    /// <summary>For the journal: nothing in it tells which printer it is.</summary>
    public string Name { get; }

    /// <summary>Of the cartridge it is about, in the form #RRGGBB; empty for anything else.</summary>
    public IReadOnlyList<string> Colors { get; private init; } = [];

    /// <summary>The delay it sets; null for anything else.</summary>
    public int? Minutes { get; private init; }

    /// <summary>The level it sets; null for anything else.</summary>
    public SoundLevel? Sound { get; private init; }

    /// <summary>The language it sets; null for anything else.</summary>
    public LanguageCode? Language { get; private init; }

    public string Path { get; }

    public ReadOnlyMemory<byte> Body { get; }

    /// <summary>The printer itself offers this change, on the page that was just read.</summary>
    public Func<ReadOnlyMemory<byte>, bool> IsOffered { get; }

    /// <summary>The page can be read and speaks of what is changed: without that, a change that is no longer offered proves nothing.</summary>
    public Func<ReadOnlyMemory<byte>, bool> IsAbout { get; }

    /// <summary>Everything the change does not concern is the same on the two pages.</summary>
    public Func<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>, bool> LeavesTheRest { get; }

    private PrinterWrite(
        PrinterWriteKind kind, string name, string path, string body, Func<ReadOnlyMemory<byte>, bool> isOffered,
        Func<ReadOnlyMemory<byte>, bool> isAbout, Func<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>, bool> leavesTheRest) =>
        (Kind, Name, Path, Body, IsOffered, IsAbout, LeavesTheRest) = (kind, name, path, Encoding.UTF8.GetBytes(body), isOffered, isAbout, leavesTheRest);

    /// <summary>Tells an HP printer to go on with a cartridge that is almost empty, as "Continue" does on its screen.</summary>
    /// <param name="label">The colors of the cartridge, as the printer writes them: "CMY", "K".</param>
    /// <exception cref="ArgumentException">This is not the label of a cartridge.</exception>
    public static PrinterWrite ContinueWithCartridge(string label)
    {
        if (!HpCartridgesPage.IsLabel(label)) throw new ArgumentException("Not the label of a cartridge.", nameof(label));
        return new(PrinterWriteKind.ContinueWithCartridge, $"continue with the cartridge {label}", HpCartridgesPage.Path, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <ConsumableConfigDyn xmlns="http://www.hp.com/schemas/imaging/con/ledm/consumableconfigdyn/2007/11/19" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:schemaLocation="http://www.hp.com/schemas/imaging/con/ledm/consumableconfigdyn/2007/11/19 ConsumableConfigDyn.xsd">
            	<ConsumableInfo>
            		<ConsumableLabelCode xmlns="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/">{label}</ConsumableLabelCode>
            		<ConsumableStateAvailableActions xmlns="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/">
            			<ConsumableState>veryLow</ConsumableState>
            			<SelectedAction>continue</SelectedAction>
            		</ConsumableStateAvailableActions>
            	</ConsumableInfo>
            </ConsumableConfigDyn>

            """.ReplaceLineEndings("\n"),
            page => HpCartridgesPage.Waiting(page).Contains(label),
            page => HpCartridgesPage.Has(page, label),
            (before, after) => HpCartridgesPage.IsSameApartFrom(label, before, after)) { Colors = HpCartridgesPage.ColorsOf(label) };
    }

    /// <summary>Sets after how long an HP printer goes to sleep, as its own page does.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No printer offers such a delay.</exception>
    public static PrinterWrite SleepAfter(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minutes, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minutes, LongestSleep);
        return new(PrinterWriteKind.Sleep, string.Create(CultureInfo.InvariantCulture, $"sleep after {minutes} minutes"), HpConfigPage.Path, string.Create(CultureInfo.InvariantCulture, $"""
            <prdcfgdyn2:ProductConfigDyn xmlns:dd="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/" xmlns:prdcfgdyn2="http://www.hp.com/schemas/imaging/con/ledm/productconfigdyn/2009/03/16"><prdcfgdyn2:ProductSettings><dd:PowerSaveTimeout>{minutes}minutes</dd:PowerSaveTimeout></prdcfgdyn2:ProductSettings></prdcfgdyn2:ProductConfigDyn>
            """),
            page => HpSleepPage.MinutesOf(page) is { } now && now != minutes,
            page => HpSleepPage.MinutesOf(page) is not null,
            HpSleepPage.IsSameApartFrom) { Minutes = minutes };
    }

    /// <summary>Sets how loud the keys of an HP printer are.</summary>
    /// <exception cref="ArgumentOutOfRangeException">This is not a level.</exception>
    public static PrinterWrite KeySoundAt(SoundLevel level)
    {
        var word = HpKeySoundPage.Write(level);
        return new(PrinterWriteKind.KeySound, $"key sound {word}", HpConfigPage.Path, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <prdcfgdyn2:ProductConfigDyn xmlns:dd="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/" xmlns:prdcfgdyn2="http://www.hp.com/schemas/imaging/con/ledm/productconfigdyn/2009/03/16"><prdcfgdyn2:ProductSettings><dd:KeyPressVolume>{word}</dd:KeyPressVolume></prdcfgdyn2:ProductSettings></prdcfgdyn2:ProductConfigDyn>

            """.ReplaceLineEndings("\n"),
            page => HpKeySoundPage.LevelOf(page) is { } now && now != level,
            page => HpKeySoundPage.LevelOf(page) is not null,
            HpKeySoundPage.IsSameApartFrom) { Sound = level };
    }

    /// <summary>Sets the language of the screen of an HP printer, and not its country.</summary>
    /// <exception cref="ArgumentException">This is not a language.</exception>
    public static PrinterWrite ScreenLanguageTo(LanguageCode language)
    {
        if (language == default) throw new ArgumentException("Not a language.", nameof(language));
        return new(PrinterWriteKind.ScreenLanguage, $"screen language {language}", HpConfigPage.Path, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <prdcfgdyn2:ProductConfigDyn xmlns:dd="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/" xmlns:prdcfgdyn="http://www.hp.com/schemas/imaging/con/ledm/productconfigdyn/2007/11/05" xmlns:prdcfgdyn2="http://www.hp.com/schemas/imaging/con/ledm/productconfigdyn/2009/03/16"><prdcfgdyn2:ProductSettings><prdcfgdyn:ProductLanguage><dd:DeviceLanguage>{language}</dd:DeviceLanguage></prdcfgdyn:ProductLanguage></prdcfgdyn2:ProductSettings></prdcfgdyn2:ProductConfigDyn>
            """.ReplaceLineEndings("\n"),
            page => HpLanguagePage.LanguageOf(page) is { } now && now != language,
            page => HpLanguagePage.LanguageOf(page) is not null,
            HpLanguagePage.IsSameApartFrom) { Language = language };
    }
}
