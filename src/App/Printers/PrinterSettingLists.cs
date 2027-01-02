using PrinterApp.App.Printing;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Settings;

namespace PrinterApp.App.Printers;

internal static class PrinterSettingLists
{
    /// <summary>Null when no address is known.</summary>
    public static DeviceSettingsReader? SettingsReader(this RegisteredPrinter printer) =>
        printer.Hosts.FirstOrDefault() is { } host ? new(host, printer.Identity.Model, printer.Services) : null;

    public static PrinterSettingList ToList(this DeviceSettings settings) =>
        new(settings.IsComplete, [.. settings.Items.Select(ToSetting).OfType<PrinterSetting>()]);

    public static KeySoundLevel ToLevel(this SoundLevel level) => Enum.Parse<KeySoundLevel>(level.ToString());

    /// <returns>Null for a paper whose size is not known: its name would say nothing.</returns>
    private static PrinterSetting? ToSetting(DeviceSetting setting)
    {
        var isPaper = setting.Kind == SettingKind.DefaultPaper;
        var paper = isPaper && setting.Text is { } name ? PaperNames.Read(name) : null;
        return isPaper && paper is null ? null : new(
            Enum.Parse<PrinterSettingKind>(setting.Kind.ToString()), Enum.Parse<PrinterSettingClass>(setting.Class.ToString()),
            Enum.Parse<PrinterSettingSource>(setting.Source.ToString()), setting.Minutes, setting.Choices, setting.IsOn,
            setting.Sound?.ToLevel(), [.. setting.SoundChoices.Select(s => s.ToLevel())],
            [.. setting.LanguageChoices.Select(l => l.ToString())], isPaper ? null : setting.Text, paper);
    }
}
