namespace PrinterApp.Devices.Hp;

/// <param name="Page">Null when the printer did not give it.</param>
/// <param name="Port">Where the page came from; 0 without a page.</param>
/// <param name="HasAnswered">Without a page: the printer surely does not have it.</param>
internal sealed record HpAnswer(ReadOnlyMemory<byte>? Page, bool HasAnswered, int Port = 0);
