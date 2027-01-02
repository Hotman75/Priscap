using PrinterApp.Devices.Hp;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Settings;

/// <summary>
/// Asks a printer how it is set: first in the standard way, then in the pages of its maker when they are known.
/// Only reads.
/// </summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class DeviceSettingsReader(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private const string Paper = "media-default", Version = "printer-firmware-string-version";

    /// <summary>More than any real version or name of paper.</summary>
    private const int LongestText = 80;

    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Never fails: what is not told is left out.</summary>
    public async Task<DeviceSettings> ReadAsync(CancellationToken cancellationToken)
    {
        var standard = await ReadStandardAsync(cancellationToken);
        // A scanner alone has nothing to be asked: that is not a silence.
        if (!HpPageReader.IsHp(model)) return standard ?? new(true, true, []);
        var items = standard?.Items.ToList() ?? [];
        bool hasAnswered = standard is { HasAnswered: true }, isComplete = standard is not { IsComplete: false }, isSilent = false;
        var reader = new HpPageReader(host, services, _options);
        // One after the other: the small server of a printer does not like to be hurried.
        foreach (var path in HpSettingsPages.Paths)
        {
            var answer = await reader.ReadAsync(path, cancellationToken);
            isComplete &= answer.HasAnswered;
            // Silent once, it would be waited for again at each page.
            if (isSilent = answer.IsSilent) break;
            hasAnswered = true;
            if (answer.Page is { } page) items.AddRange(HpSettingsPages.Read(path, page));
        }
        if (!isSilent) isComplete &= await AddChoicesAsync(items, cancellationToken);
        return new(hasAnswered, isComplete, items);
    }

    /// <summary>What can be changed from the app. A printer that does not tell it is only read.</summary>
    /// <returns>False when the printer did not answer.</returns>
    private async Task<bool> AddChoicesAsync(List<DeviceSetting> items, CancellationToken cancellationToken)
    {
        int sleep = Find(SettingKind.Sleep), sound = Find(SettingKind.KeySound), language = Find(SettingKind.ScreenLanguage);
        if (sleep < 0 && sound < 0 && language < 0) return true;
        if (await new HpSettingChange(host, model, services, _options).CapabilitiesAsync(cancellationToken) is not { } capabilities) return false;
        if (sleep >= 0) items[sleep] = items[sleep] with { Choices = HpSleepPage.Choices(capabilities) };
        if (sound >= 0) items[sound] = items[sound] with { SoundChoices = HpKeySoundPage.Choices(capabilities) };
        if (language >= 0) items[language] = items[language] with { LanguageChoices = HpLanguagePage.Choices(capabilities) };
        return true;

        int Find(SettingKind kind) => items.FindIndex(s => s.Kind == kind && s.Source == SettingSource.Maker);
    }

    /// <returns>Null when the device does not speak the standard of printers.</returns>
    private async Task<DeviceSettings?> ReadStandardAsync(CancellationToken cancellationToken)
    {
        if (ServiceAddresses.Ipp(host, services) is not { } address) return null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.AnswerTimeout);
        try
        {
            using var client = new IppClient(address, ServiceAddresses.IppOptions(_options));
            var response = await client.GetPrinterAttributesAsync([Paper, Version], cancellationToken: deadline.Token);
            if (!response.IsSuccess) return new(true, !IsForNow(response.Status), []);
            return new(true, true, [.. new[] { Read(SettingKind.DefaultPaper, Paper), Read(SettingKind.SoftwareVersion, Version) }.OfType<DeviceSetting>()]);

            DeviceSetting? Read(SettingKind kind, string name) =>
                response.Printer.TryGetFirst(name, out var value) && value.AsText()?.Trim() is { Length: > 0 and <= LongestText } text && !text.Any(char.IsControl)
                    ? new(kind, SettingSource.Standard) { Text = text } : null;
        }
        catch (Exception ex) when (ex is IppTransportException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(false, false, []);
        }
    }

    private static bool IsForNow(IppStatus status) => status is IppStatus.Busy or IppStatus.ServiceUnavailable or IppStatus.TemporaryError;
}
