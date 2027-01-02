using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads how loud the keys of an HP printer are, and the levels it allows.</summary>
internal static class HpKeySoundPage
{
    private const string Volume = "KeyPressVolume", Support = "KeyPressVolumeSupport";

    public static readonly HpChangeable<SoundLevel> Setting = new(Choices, LevelOf, PrinterWrite.KeySoundAt);

    /// <returns>The quietest first; empty when the printer does not let it be changed.</returns>
    public static IReadOnlyList<SoundLevel> Choices(ReadOnlyMemory<byte> capabilities) =>
        [.. HpConfigPage.Allowed(capabilities, Support, Volume).Select(Read).OfType<SoundLevel>().Distinct().Order()];

    /// <summary>Null when the page does not tell it, or not clearly.</summary>
    public static SoundLevel? LevelOf(ReadOnlyMemory<byte> page) =>
        HpSettingsPages.Read(HpConfigPage.Path, page).FirstOrDefault(s => s.Kind == SettingKind.KeySound)?.Sound;

    public static bool IsSameApartFrom(ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) => HpConfigPage.IsSameApartFrom([Volume], before, after);

    /// <summary>Null for a word that is not known.</summary>
    public static SoundLevel? Read(string? word) => word switch
    {
        "off" => SoundLevel.Off,
        "soft" => SoundLevel.Soft,
        "medium" => SoundLevel.Medium,
        "loud" => SoundLevel.Loud,
        _ => null,
    };

    public static string Write(SoundLevel level) => level switch
    {
        SoundLevel.Off => "off",
        SoundLevel.Soft => "soft",
        SoundLevel.Medium => "medium",
        SoundLevel.Loud => "loud",
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };
}
