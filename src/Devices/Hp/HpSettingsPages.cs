using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using PrinterApp.Devices.Settings;

namespace PrinterApp.Devices.Hp;

/// <summary>
/// Reads the settings in the pages of an HP printer (LEDM). The same pages hold its serial number and its
/// identifiers: only the elements named here are looked at. A value of another form is left out.
/// </summary>
internal static partial class HpSettingsPages
{
    /// <summary>In the order they are asked for.</summary>
    public static readonly IReadOnlyList<string> Paths = ["/DevMgmt/ProductConfigDyn.xml", "/FirmwareUpdate/WebFWUpdate/Config", "/ePrint/ePrintConfigDyn.xml"];

    private const int MinutesPerHour = 60;

    /// <param name="path">One of <see cref="Paths"/>: a name such as "Status" means something in one page only.</param>
    public static IReadOnlyList<DeviceSetting> Read(string path, ReadOnlyMemory<byte> page)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(page.ToArray()), new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var root = XDocument.Load(reader).Root!;
            return [.. Settings(path, name => Value(root, name)).OfType<DeviceSetting>()];
        }
        catch (XmlException)
        {
            return [];
        }
    }

    private static IEnumerable<DeviceSetting?> Settings(string path, Func<string, string?> value)
    {
        if (path == Paths[0])
        {
            yield return Delay(SettingKind.Sleep, value("PowerSaveTimeout"));
            yield return Delay(SettingKind.AutoOff, value("AutoOffTime"));
            yield return Sound(value("KeyPressVolume"));
            yield return Language(value("DeviceLanguage"));
            yield return Switch(SettingKind.AdminPassword, value("PasswordStatus"), "set", "notSet");
        }
        else if (path == Paths[1])
        {
            yield return Switch(SettingKind.UpdateCheck, value("AutomaticCheck"), "enabled", "disabled");
            yield return Switch(SettingKind.AutomaticUpdates, value("AutomaticUpdate"), "enabled", "disabled");
        }
        else if (path == Paths[2])
        {
            yield return Switch(SettingKind.OnlineServices, value("Status"), "enabled", "disabled");
        }
    }

    /// <summary>Null as well when the page says two different things.</summary>
    private static string? Value(XElement root, string name) =>
        root.Descendants().Where(e => !e.HasElements && e.Name.LocalName == name).Select(e => e.Value.Trim()).Distinct().Take(2).ToList() is [var only] ? only : null;

    private static DeviceSetting Of(SettingKind kind) => new(kind, SettingSource.Maker);

    private static DeviceSetting? Delay(SettingKind kind, string? value)
    {
        if (value is null) return null;
        if (value is "off" or "never" or "disabled") return Of(kind) with { Minutes = 0 };
        return Duration().Match(value) is { Success: true } match && int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture) is > 0 and var count
            ? Of(kind) with { Minutes = match.Groups["unit"].Value == "hour" ? count * MinutesPerHour : count }
            : null;
    }

    private static DeviceSetting? Sound(string? value) => value switch
    {
        "off" => Of(SettingKind.KeySound) with { Sound = SoundLevel.Off },
        "soft" => Of(SettingKind.KeySound) with { Sound = SoundLevel.Soft },
        "medium" => Of(SettingKind.KeySound) with { Sound = SoundLevel.Medium },
        "loud" => Of(SettingKind.KeySound) with { Sound = SoundLevel.Loud },
        _ => null,
    };

    private static DeviceSetting? Language(string? value) =>
        value is not null && LanguageCode().IsMatch(value) ? Of(SettingKind.ScreenLanguage) with { Text = value } : null;

    private static DeviceSetting? Switch(SettingKind kind, string? value, string on, string off) =>
        value == on ? Of(kind) with { IsOn = true } : value == off ? Of(kind) with { IsOn = false } : null;

    [GeneratedRegex(@"^(?<count>[0-9]{1,4})(?<unit>minute|hour)s?$", RegexOptions.CultureInvariant)]
    private static partial Regex Duration();

    [GeneratedRegex(@"^[a-z]{2,3}(-[A-Za-z]{4})?(-[A-Za-z]{2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageCode();
}
