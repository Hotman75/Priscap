using PrinterApp.Devices.Writing;

namespace PrinterApp.Devices.Hp;

/// <summary>A setting of an HP printer that the app can change.</summary>
/// <param name="Choices">The values that the page of what it allows gives; empty when the setting cannot be changed.</param>
/// <param name="Read">The value on the page of its settings; null when it is not told.</param>
/// <param name="Write">The one form that sets it.</param>
internal sealed record HpChangeable<T>(Func<ReadOnlyMemory<byte>, IReadOnlyList<T>> Choices, Func<ReadOnlyMemory<byte>, T?> Read, Func<T, PrinterWrite> Write)
    where T : struct;
