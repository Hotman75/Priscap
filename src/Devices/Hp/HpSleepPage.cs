using System.Globalization;
using System.Text.RegularExpressions;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads the delay before an HP printer goes to sleep, and the delays it allows.</summary>
internal static partial class HpSleepPage
{
    private const string Delay = "PowerSaveTimeout", Support = "PowerSaveTimerSupport";

    public static readonly HpChangeable<int> Setting = new(Choices, MinutesOf, PrinterWrite.SleepAfter);

    /// <returns>In minutes, the shortest first; empty when the printer does not let it be changed.</returns>
    public static IReadOnlyList<int> Choices(ReadOnlyMemory<byte> capabilities) =>
        [.. HpConfigPage.Allowed(capabilities, Support, Delay).Select(v => InMinutes().Match(v)).Where(m => m.Success)
            .Select(m => int.Parse(m.Groups["count"].Value, CultureInfo.InvariantCulture)).Where(m => m > 0).Distinct().Order()];

    /// <summary>Null when the page does not tell it, or not clearly.</summary>
    public static int? MinutesOf(ReadOnlyMemory<byte> page) =>
        HpSettingsPages.Read(HpConfigPage.Path, page).FirstOrDefault(s => s.Kind == SettingKind.Sleep)?.Minutes;

    public static bool IsSameApartFrom(ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) => HpConfigPage.IsSameApartFrom([Delay], before, after);

    /// <summary>The only form that was recorded: a delay written otherwise is not offered.</summary>
    [GeneratedRegex("^(?<count>[0-9]{1,3})minutes$", RegexOptions.CultureInvariant)]
    private static partial Regex InMinutes();
}
