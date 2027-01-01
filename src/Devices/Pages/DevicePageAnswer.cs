namespace PrinterApp.Devices.Pages;

/// <param name="Address">Null when no page was found.</param>
/// <param name="IsSilent">No page was found, but something took the question and never answered: it may be waking up.</param>
public sealed record DevicePageAnswer(Uri? Address, bool IsSilent);
