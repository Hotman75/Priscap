using PrinterApp.Storage.Journal;
using PrinterApp.Tests;

namespace PrinterApp.Storage.Tests;

public sealed class LocalJournalTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Private_values_are_never_written()
    {
        // Canaries: made-up values of every kind the app handles.
        string[] canaries =
        [
            "SN-CANARY-4417", "Canary-Wifi", "192.0.2.77", "02:00:5e:10:20:30", "02-00-5E-10-20-31",
            "fe80::200:5eff:fe10:2030", "2001:db8:0:0:8:800:200c:417a", "canary@mail.example", "canaryuser",
        ];
        var journal = new LocalJournal(_folder.Root);
        journal.Privacy.Hide("SN-CANARY-4417", "serial");
        journal.Privacy.Hide("Canary-Wifi", "wifi");

        foreach (var value in canaries.SkipLast(1)) journal.Information($"Read \"{value}\" from the printer");
        journal.Failure(new IOException(@"Could not open C:\Users\canaryuser\Documents\report.pdf at http://192.0.2.77:631/ipp"));

        var text = File.ReadAllText(Assert.Single(Directory.GetFiles(_folder.Root)));
        Assert.All(canaries, value => Assert.DoesNotContain(value, text, StringComparison.OrdinalIgnoreCase));
        Assert.Contains("<serial-1>", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_value_keeps_the_same_alias()
    {
        var filter = new PrivacyFilter();
        Assert.Equal("<ip-1> <ip-2> <ip-1>", filter.Clean("192.0.2.1 192.0.2.2 192.0.2.1"));
    }

    [Theory]
    [InlineData("No answer from 192.0.2.77.", "No answer from <ip-1>.")]
    [InlineData("192.0.2.1, then 192.0.2.15", "<ip-1>, then <ip-2>")]
    [InlineData("No such host: Printer-Upstairs.local.", "No such host: <host-1>.")]
    public void An_address_is_hidden_whole(string text, string expected)
    {
        var filter = new PrivacyFilter();
        filter.Clean(text);
        Assert.Equal(expected, filter.Clean(text));
    }

    [Theory]
    [InlineData("12:34:56.789 done")]
    [InlineData("version 0.1.0")]
    [InlineData("System.IO.IOException: at Printer::Read")]
    public void Ordinary_text_is_left_alone(string text) => Assert.Equal(text, new PrivacyFilter().Clean(text));

    [Theory]
    [InlineData(@"Access to the path 'D:\Papers\Divorce letter.pdf' is denied.", "Access to the path '<file-1>.pdf' is denied.")]
    [InlineData(@"Could not find file ""\\nas\home\l'avis 2026.docx"".", @"Could not find file ""<file-1>.docx"".")]
    [InlineData(@"Access to the path 'D:\Papers\Lettre d'amour.pdf' is denied, not 'D:\Other.pdf'.", "Access to the path '<file-1>.pdf' is denied, not '<file-2>.pdf'.")]
    public void Names_of_documents_are_hidden(string text, string expected) =>
        Assert.Equal(expected, new PrivacyFilter().Clean(text));

    [Theory]
    [InlineData("read:2001:db8:0:0:8:800:200c:417a", "read:<ip-1>")]
    [InlineData("address:fe80::1: refused", "address:<ip-1>: refused")]
    [InlineData("http://[fe80::1]:631/ipp", "http://[<ip-1>]:631/ipp")]
    [InlineData("prefix 2001:db8::", "prefix <ip-1>")]
    public void An_address_stuck_to_other_text_is_hidden(string text, string expected) =>
        Assert.Equal(expected, new PrivacyFilter().Clean(text));

    [Fact]
    public void Only_a_week_of_logs_is_kept()
    {
        var today = DateTime.Today;
        for (var i = 0; i < 10; i++) File.WriteAllText(_folder[$"{today.AddDays(-i):yyyy-MM-dd}.log"], "");
        File.WriteAllText(_folder["other.log"], "");
        _ = new LocalJournal(_folder.Root);
        Assert.Equal(LocalJournal.DaysKept + 1, Directory.GetFiles(_folder.Root).Length);
        Assert.True(File.Exists(_folder[$"{today.AddDays(-6):yyyy-MM-dd}.log"]));
    }
}
