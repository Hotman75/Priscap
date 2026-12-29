using PrinterApp.App.Settings;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly List<Exception> _reported = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Choices_survive_a_restart()
    {
        var chosen = new AppSettings(ThemeChoice.Dark, LanguageChoice.French, InkSavingChoice.Balanced, UpdateCheckChoice.Never);
        Open().Save(chosen);
        Assert.Equal(chosen, Open().Current);
    }

    [Fact]
    public void Only_a_real_change_is_announced()
    {
        var service = Open();
        var announced = new List<AppSettings>();
        service.Changed += announced.Add;
        var chosen = new AppSettings(ThemeChoice.Light, LanguageChoice.System, InkSavingChoice.None, UpdateCheckChoice.Daily);
        service.Save(chosen);
        service.Save(chosen);
        Assert.Equal([chosen], announced);
    }

    [Fact]
    public void A_choice_that_cannot_be_saved_is_not_applied()
    {
        var service = Open();
        Directory.CreateDirectory(_folder["settings.json"]);
        var error = Assert.Throws<BridgeException>(
            () => service.Save(new AppSettings(ThemeChoice.Dark, LanguageChoice.System, InkSavingChoice.None, UpdateCheckChoice.Daily)));
        Assert.Equal(BridgeErrorCodes.StorageFailed, error.Code);
        Assert.Equal(AppSettings.Default, service.Current);
    }

    [Fact]
    public void A_file_older_than_a_choice_keeps_the_others()
    {
        File.WriteAllText(_folder["settings.json"], """{"version":1,"data":{"theme":"dark"}}""");
        Assert.Equal(new AppSettings(ThemeChoice.Dark, LanguageChoice.System, InkSavingChoice.None, UpdateCheckChoice.Daily), Open().Current);
        Assert.Empty(_reported);
    }

    [Fact]
    public void Settings_locked_at_the_start_only_lose_what_is_changed()
    {
        Open().Save(new AppSettings(ThemeChoice.Dark, LanguageChoice.French, InkSavingChoice.Balanced, UpdateCheckChoice.Never));
        var chosen = new AppSettings(ThemeChoice.Light, LanguageChoice.System, InkSavingChoice.None, UpdateCheckChoice.Daily);
        SettingsService service;
        using (File.Open(_folder["settings.json"], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            service = Open();
            Assert.Throws<BridgeException>(() => service.Save(chosen));
        }
        Assert.Equal(new AppSettings(ThemeChoice.Light, LanguageChoice.French, InkSavingChoice.Balanced, UpdateCheckChoice.Never), service.Save(chosen));
        Assert.Equal(service.Current, Open().Current);
        Assert.Single(Directory.GetFiles(_folder.Root));
    }

    private SettingsService Open() => new(new DataFolder(_folder.Root), _reported.Add);
}
