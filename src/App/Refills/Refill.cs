using System.Text.Json.Serialization;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Refills;

/// <summary>A cartridge that the user refilled: its level is no longer told, or no longer true.</summary>
/// <param name="Pages">What the printer had printed by then.</param>
/// <param name="FullPages">How many pages a full one printed until then. Null when it was not known.</param>
/// <param name="WasGood">The printer told a good level even so: the level says nothing of a change of cartridge.</param>
internal sealed record Refill(DateTimeOffset At, long Pages, PageCounter Counter, int? FullPages, bool WasGood = false)
{
    /// <summary>False for what a damaged file may hold.</summary>
    [JsonIgnore]
    public bool IsWhole => Pages >= 0 && FullPages is null or > 0 && Enum.IsDefined(Counter);

    /// <summary>Null when the printer no longer counts in the same way, or started again from zero.</summary>
    public long? PagesAt(PageCount now) => now.Counter == Counter && now.Number >= Pages ? now.Number - Pages : null;
}
