namespace PrinterApp.Devices.Settings;

/// <param name="HasAnswered">False when the printer was asked and stayed silent: what it has is not known.</param>
/// <param name="IsComplete">False when it could not tell everything for now: a setting that is missing may exist.</param>
/// <param name="Items">Only what was told and understood, each kind once.</param>
public sealed record DeviceSettings(bool HasAnswered, bool IsComplete, IReadOnlyList<DeviceSetting> Items);
