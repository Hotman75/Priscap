using System.Text.Json.Serialization;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>What the user paid for a cartridge, now and before.</summary>
/// <param name="Amount">Zero when the price was forgotten and only the old ones are left.</param>
/// <param name="History">The oldest first. Null in a file that was written before it was kept.</param>
internal sealed record StoredPrice(double Amount, string Currency, IReadOnlyList<PriceNote>? History = null)
{
    /// <summary>More are of no use: the oldest leave first.</summary>
    private const int MostNotes = 200;

    [JsonIgnore]
    public CartridgePrice? Current => Amount > 0 ? new(Amount, Currency) : null;

    [JsonIgnore]
    public bool IsWhole => Currency is { Length: 3 } && Amount is >= 0 and <= PageCosting.HighestPrice && (Amount > 0 || History is { Count: > 0 });

    /// <summary>What a cartridge cost. A price typed once it was last seen is that of the next one.</summary>
    public PaidPrice? Of(Stay stay)
    {
        List<PriceNote> notes = [.. Notes];
        var note = notes.FindLast(n => n.IsForThen && n.At >= stay.Since && n.At < stay.Until)
            ?? notes.FindLast(n => !n.IsForThen && (stay.Until is null || n.At <= stay.LastSeen));
        return note?.Price is { } price ? new(price, IsCarried: !note.IsForThen && note.At <= stay.After) : null;
    }

    public StoredPrice With(CartridgePrice? price, DateTimeOffset at) =>
        new(price?.Amount ?? 0, price?.Currency ?? Currency, Kept([.. Notes, new(at, price, IsForThen: false)]));

    /// <param name="at">When the cartridge was put in.</param>
    public StoredPrice WithOld(CartridgePrice? price, DateTimeOffset at) =>
        this with { History = Kept([.. Notes.Where(n => !(n.IsForThen && n.At == at)), new(at, price, IsForThen: true)]) };

    private IEnumerable<PriceNote> Notes => History?.Where(n => n is { IsWhole: true })
        // Nothing tells when it was typed: it is taken for the price of all of them.
        ?? (Current is { } price ? [new(DateTimeOffset.MinValue, price, IsForThen: false)] : []);

    private static List<PriceNote> Kept(List<PriceNote> notes) => notes.Count > MostNotes ? notes[^MostNotes..] : notes;
}

/// <param name="IsCarried">Typed for a cartridge before it, and not since.</param>
internal sealed record PaidPrice(CartridgePrice Price, bool IsCarried);

/// <param name="Price">Null when it was forgotten.</param>
/// <param name="IsForThen">Typed later for a cartridge put in at that moment, and for that one only.</param>
internal sealed record PriceNote(DateTimeOffset At, CartridgePrice? Price, bool IsForThen)
{
    [JsonIgnore]
    public bool IsWhole => Price is null or { Currency.Length: 3, Amount: > 0 and <= PageCosting.HighestPrice };
}
