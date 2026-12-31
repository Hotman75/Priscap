using System.Net;
using PrinterApp.App.Documents;
using PrinterApp.App.Phone;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;

namespace PrinterApp.App.Tests;

public sealed class PhoneServiceTests : PhoneTest
{
    [Fact]
    public async Task Nothing_answers_before_the_screen_opens_nor_after_it_closes()
    {
        Assert.Equal((PhoneStage.Off, null, false), (Phone.State.Stage, Phone.Address, Phone.IsBusy));
        await OpenAsync();
        var address = Phone.Address!;
        Assert.True(Phone.IsBusy);
        using (var page = await AskAsync("")) Assert.Equal("page", await page.Content.ReadAsStringAsync(Cancel));

        Phone.Close("a");
        Assert.Equal((PhoneStage.Off, null, null, false), (Phone.State.Stage, Phone.State.Code, Phone.Address, Phone.IsBusy));
        // Windows itself may still answer for the port: nothing of the page may come.
        try
        {
            using var after = await AskAsync("", address);
            Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
        }
        catch (HttpRequestException)
        {
            // Nobody listens anymore.
        }
    }

    [Fact]
    public async Task Each_opening_has_its_own_secret()
    {
        await OpenAsync();
        var first = Phone.Address!;
        await OpenAsync();
        Assert.NotEqual(first, Phone.Address);
        using var old = await AskAsync("state", first);
        Assert.False(old.IsSuccessStatusCode);
        using var guessed = await AskAsync("state", new Uri(new Uri(Phone.Address!), "/test/").ToString());
        Assert.False(guessed.IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_code_waits_for_the_network_to_be_private_and_then_shows_by_itself()
    {
        var home = FakeNetworks.Home();
        Networks.Now = home with { IsPublic = true, Doors = [] };
        Phone.Open("a");
        await UntilAsync(() => Phone.State.Stage == PhoneStage.PublicNetwork);
        Assert.Equal(("Home", null), (Phone.State.Network, Phone.State.Code));

        Networks.Now = home;
        await UntilAsync(() => Phone.State.Stage == PhoneStage.Ready);
        Assert.NotNull(Phone.State.Code);
        Assert.Equal([PhoneStage.PublicNetwork, PhoneStage.Ready], States.Select(s => s.Stage));
    }

    [Fact]
    public async Task Without_network_or_without_any_door_the_screen_says_so()
    {
        var home = FakeNetworks.Home();
        Networks.Now = null;
        Phone.Open("a");
        await UntilAsync(() => Phone.State.Stage == PhoneStage.NoNetwork);
        Networks.Now = home with { Doors = [] };
        await UntilAsync(() => Phone.State.Stage == PhoneStage.Blocked);
        Networks.Now = home;
        await UntilAsync(() => Phone.State.Stage == PhoneStage.Ready);
        Networks.Now = null;
        await UntilAsync(() => Phone.State.Stage == PhoneStage.NoNetwork);
        Assert.Null(Phone.Address);
    }

    [Fact]
    public async Task A_code_that_nobody_reads_goes_out_and_can_be_shown_again()
    {
        Restart(patience: TimeSpan.FromMilliseconds(200));
        Phone.Open("a");
        await UntilAsync(() => States.Any(s => s.Stage == PhoneStage.Expired));
        Assert.Equal((null, null), (Phone.State.Code, Phone.Address));
        Phone.Open("a");
        await UntilAsync(() => States.Count(s => s.Stage == PhoneStage.Ready) == 2);
    }

    [Fact]
    public async Task A_photo_waits_on_the_screen_with_its_picture()
    {
        await OpenAsync();
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("Été à la mer.JPG", ImageDocuments.Oriented(6)));

        var photo = Assert.Single(Phone.State.Files);
        Assert.Equal(("Été à la mer.jpg", 1), (photo.Name, photo.Pages));
        using var picture = Content.Find(photo.Picture!)!.Open();
        Assert.True(picture.Length > 100);
        Assert.Equal(photo.Id, Assert.Single(States[^1].Files).Id);

        Phone.Close("a");
        Assert.True(Phone.IsBusy);
        Assert.Single(Phone.State.Files);
    }

    [Fact]
    public async Task A_document_is_counted_and_a_locked_one_is_kept_too()
    {
        await OpenAsync();
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("Ticket.pdf", PageDocuments.MixedSizes()));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("Locked.pdf", TextDocuments.EmbeddedFont("secret")));
        Assert.Equal([("Ticket.pdf", 4, null), ("Locked.pdf", 0, null)], Phone.State.Files.Select(f => (f.Name, f.Pages, f.Picture)));
    }

    [Fact]
    public async Task What_the_app_cannot_open_is_refused_and_leaves_nothing()
    {
        await OpenAsync();
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await SendAsync("Notes.txt", "Hello"u8.ToArray()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync("Broken.pdf", [.. "%PDF-1.7\n"u8, .. new byte[300]]));
        Assert.Empty(Phone.State.Files);
        Assert.Empty(Directory.GetFiles(PhoneFolder, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_recent_phone_photo_becomes_a_jpeg_when_the_computer_can_read_it()
    {
        // Its kind is written inside: the name may lie.
        byte[] photo = [0, 0, 0, 24, .. "ftypheic"u8, .. new byte[40]];
        await OpenAsync();
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await SendAsync("IMG_1.heic", photo));
        Converter.Result = ImageDocuments.Oriented(1);
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("IMG_1.heic", photo));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("IMG_2.jpg", photo));
        Assert.Equal(["IMG_1.jpg", "IMG_2.jpg"], Phone.State.Files.Select(f => f.Name));
        Assert.All(Phone.State.Files, f => Assert.NotNull(f.Picture));
    }

    [Theory]
    [InlineData(@"..\..\evil.pdf")]
    [InlineData("../../evil.pdf")]
    [InlineData(@"C:\Windows\evil.pdf")]
    [InlineData("evil.pdf:hidden")]
    [InlineData("CON.pdf")]
    [InlineData("...")]
    public async Task A_name_never_leads_out_of_the_folder(string name)
    {
        await OpenAsync();
        await SendAsync(name, PageDocuments.MixedSizes());
        var kept = Assert.Single(Phone.Take(50, path => path));
        Assert.StartsWith(PhoneFolder + Path.DirectorySeparatorChar, Path.GetFullPath(kept), StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(kept));
        Assert.Equal(-1, Path.GetFileName(kept).IndexOfAny(['\\', '/', ':']));
    }

    [Fact]
    public async Task Files_are_taken_once_and_open_like_dropped_ones()
    {
        await OpenAsync();
        await SendAsync("One.pdf", PageDocuments.MixedSizes());
        await SendAsync("Two.jpg", ImageDocuments.Oriented(1));
        var picture = Phone.State.Files[1].Picture!;

        var taken = Phone.Take(50, path => path);
        Assert.Equal(["One.pdf", "Two.jpg"], taken.Select(Path.GetFileName));
        Assert.Empty(Phone.Take(50, path => path));
        Assert.Empty(States[^1].Files);
        Assert.Null(Content.Find(picture));
        Assert.Equal(PhoneStage.Ready, Phone.State.Stage);

        var token = Documents.Offer(taken[0]);
        Assert.Equal(DocumentChoiceStatus.Opened, (await Documents.OpenDroppedAsync(token, Cancel)).Status);
    }

    [Fact]
    public async Task What_there_is_no_room_for_waits_with_the_phone()
    {
        await OpenAsync();
        foreach (var name in new[] { "1.png", "2.png", "3.png" }) await SendAsync(name, ImageDocuments.OnePixel());
        Assert.Equal(["1.png", "2.png"], Phone.Take(2, path => path).Select(Path.GetFileName));
        Assert.Empty(Phone.Take(0, path => path));
        Assert.Equal("3.png", Assert.Single(Phone.State.Files).Name);
    }

    [Fact]
    public async Task A_visit_that_ended_before_it_started_lets_nobody_in()
    {
        Phone.Close("early");
        Assert.Equal(PhoneStage.Off, Phone.Open("early").Stage);
        await OpenAsync();
        Phone.Close("another");
        Assert.Equal(PhoneStage.Ready, Phone.State.Stage);
    }

    [Fact]
    public async Task A_network_that_cannot_be_read_for_a_moment_keeps_the_code()
    {
        await OpenAsync();
        var address = Phone.Address;
        Networks.Missing = 2;
        await UntilAsync(() => Networks.Missing == 0);
        await Task.Delay(100, Cancel);
        Assert.Equal((PhoneStage.Ready, address), (Phone.State.Stage, Phone.Address));
    }

    [Fact]
    public async Task A_network_that_keeps_failing_is_told_once_each_time_it_starts()
    {
        await OpenAsync();
        for (var times = 1; times <= 2; times++)
        {
            Networks.Failing = 4;
            await UntilAsync(() => Networks.Failing == 0);
            await Task.Delay(100, Cancel);
            Assert.Equal(times, Failures.Count);
        }
    }

    [Fact]
    public async Task The_screen_knows_that_a_file_is_on_its_way()
    {
        await OpenAsync();
        await SendAsync("One.pdf", PageDocuments.MixedSizes());
        Assert.Contains(States, s => s is { Arriving: 1, Files.Count: 0 });
        await UntilAsync(() => States[^1] is { Arriving: 0, Files.Count: 1 });
        await SendAsync("Bad.pdf", [1, 2, 3]);
        await UntilAsync(() => States[^1] is { Arriving: 0, Files.Count: 1 });
        Assert.Equal(0, Phone.State.Arriving);
    }

    [Fact]
    public void The_journal_never_reads_the_name_of_a_document()
    {
        var said = PrivateFolder.WithoutNames(new FileNotFoundException("Could not find 'Letter to Paul.pdf'.", "Letter to Paul.pdf")).ToString();
        Assert.DoesNotContain("Letter", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_deleted_file_leaves_the_disk()
    {
        await OpenAsync();
        await SendAsync("One.pdf", PageDocuments.MixedSizes());
        var file = Assert.Single(Phone.State.Files);
        Phone.Remove(file.Id);
        Phone.Remove(file.Id);
        Assert.Empty(Phone.State.Files);
        Assert.Empty(Directory.GetFiles(PhoneFolder, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task No_more_files_come_than_can_be_printed_in_one_go()
    {
        await OpenAsync();
        var page = ImageDocuments.OnePixel();
        for (var i = 0; i < 50; i++) Assert.Equal(HttpStatusCode.NoContent, await SendAsync($"{i}.png", page));
        Assert.Equal(HttpStatusCode.InsufficientStorage, await SendAsync("More.png", page));
        Phone.Remove(Phone.State.Files[0].Id);
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("More.png", page));
    }

    [Fact]
    public async Task What_was_left_by_a_forced_stop_is_erased_and_nothing_stays_after_the_app()
    {
        var old = Path.Combine(PhoneFolder, "old");
        Directory.CreateDirectory(old);
        await File.WriteAllTextAsync(Path.Combine(old, "photo.jpg"), "x", Cancel);
        Restart();
        await OpenAsync();
        await SendAsync("One.pdf", PageDocuments.MixedSizes());
        await UntilAsync(() => !Directory.Exists(old));
        Phone.Dispose();
        Assert.Empty(Directory.GetDirectories(PhoneFolder));
    }

    [Fact]
    public async Task The_scanned_pages_can_be_picked_up()
    {
        await OpenAsync();
        using (var none = await AskAsync("scan.pdf")) Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);

        await ScanAsync(await AddPrinterAsync("scanner"));
        using (var state = await AskAsync("state")) Assert.Contains("\"scanPages\":3", await state.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        using (var pdf = await AskAsync("scan.pdf"))
        {
            Assert.Equal("Scan of today.pdf", pdf.Content.Headers.ContentDisposition!.FileNameStar);
            Assert.StartsWith("%PDF", await pdf.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }
        using (var picture = await AskAsync("scan-2.jpg")) Assert.Equal("Scan of today - 2.jpg", picture.Content.Headers.ContentDisposition!.FileNameStar);
        using (var beyond = await AskAsync("scan-4.jpg")) Assert.Equal(HttpStatusCode.NotFound, beyond.StatusCode);
    }

    [Fact]
    public void Settings_that_do_not_open_are_told() =>
        Assert.Equal(BridgeErrorCodes.SettingsNotOpened, Assert.Throws<BridgeException>(Phone.OpenNetworkSettings).Code);
}
