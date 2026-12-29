using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>The number to ask for in a shop, that an HP printer gives for each of its cartridges. Only reads.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class HpCartridgeReferences(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private static readonly Dictionary<char, string> Colors = new() { ['K'] = "#000000", ['C'] = "#00FFFF", ['M'] = "#FF00FF", ['Y'] = "#FFFF00" };

    /// <returns>Nothing known for another brand, which is not asked, or when it does not tell.</returns>
    public async Task<CartridgeReferences> ReadAsync(CancellationToken cancellationToken)
    {
        if (!HpPageReader.IsHp(model)) return new([], HasAnswered: true);
        var answer = await new HpPageReader(host, services, options ?? new()).ReadAsync(HpCartridgesPage.Path, cancellationToken);
        return new(answer.Page is { } page ? In(page) : [], answer.HasAnswered);
    }

    internal static IReadOnlyList<CartridgeReference> In(ReadOnlyMemory<byte> page) =>
        [.. HpCartridgesPage.Sold(page).Select(s => new CartridgeReference([.. s.Label.Select(c => Colors[c])], s.Number is null ? null : $"HP {s.Number}", s.IsSubscribed))];
}

/// <param name="HasAnswered">Whether what is missing is surely not given by the printer.</param>
public sealed record CartridgeReferences(IReadOnlyList<CartridgeReference> Known, bool HasAnswered);

/// <param name="Colors">In the form #RRGGBB.</param>
/// <param name="Reference">Null when it is not given.</param>
/// <param name="IsSubscribed">The maker sends the next one: there is nothing to buy.</param>
public sealed record CartridgeReference(IReadOnlyList<string> Colors, string? Reference, bool IsSubscribed = false)
{
    public bool IsFor(IReadOnlyList<string> colors) => colors.Count > 0 && Colors.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(colors);
}
