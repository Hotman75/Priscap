namespace PrinterApp.Devices.Hp;

/// <param name="Page">Null when the printer did not give it.</param>
/// <param name="Port">Where the page came from; 0 without a page.</param>
/// <param name="HasAnswered">Without a page: the printer surely does not have it.</param>
/// <param name="IsSilent">Nothing at all came back, not even a refusal.</param>
internal sealed record HpAnswer(ReadOnlyMemory<byte>? Page, bool HasAnswered, int Port = 0, bool IsSilent = false);
