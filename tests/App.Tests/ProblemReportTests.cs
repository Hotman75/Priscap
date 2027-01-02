using System.ComponentModel;
using PrinterApp.App.Buying;
using PrinterApp.App.Troubleshooting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Tests;

public sealed class ProblemReportTests : ISystemBrowser
{
    private readonly List<Uri> _opened = [];
    private readonly List<Exception> _failures = [];
    private Exception? _refusal;

    private Task<Nothing> OpenAsync(string summary) =>
        new ProblemReport("https://github.com/someone/something", this, _failures.Add).OpenAsync(new TroubleReport(summary), TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_summary_is_ready_to_be_read_on_the_page_of_the_project()
    {
        const string summary = "App 1.0\n- Réseau & file #2 ? a=b";
        await OpenAsync(summary);

        var page = Assert.Single(_opened);
        Assert.StartsWith("https://github.com/someone/something/issues/new?body=", page.AbsoluteUri, StringComparison.Ordinal);
        Assert.Empty(page.Fragment);
        Assert.Equal(summary, Uri.UnescapeDataString(page.Query["?body=".Length..]));
    }

    [Fact]
    public async Task A_summary_that_never_ends_is_cut()
    {
        await OpenAsync(new string('é', 100_000));
        Assert.InRange(Assert.Single(_opened).AbsoluteUri.Length, 1000, 8000);
    }

    [Fact]
    public async Task Without_a_browser_the_user_is_told()
    {
        _refusal = new Win32Exception(1155);
        var error = await Assert.ThrowsAsync<BridgeException>(() => OpenAsync("App 1.0"));
        Assert.Equal(BridgeErrorCodes.BrowserNotOpened, error.Code);
        Assert.Same(_refusal, Assert.Single(_failures));
    }

    [Fact]
    public async Task The_page_of_a_maker_is_opened_without_a_word_on_the_printer()
    {
        var sites = new MakerSiteOpener(this, _failures.Add);
        await sites.OpenAsync("EPSON XP-4200 Series", TestContext.Current.CancellationToken);
        Assert.DoesNotContain("4200", Assert.Single(_opened).AbsoluteUri, StringComparison.Ordinal);

        Assert.Equal(BridgeErrorCodes.InvalidRequest, (await Assert.ThrowsAsync<BridgeException>(() => sites.OpenAsync("Printer", TestContext.Current.CancellationToken))).Code);
        _refusal = new Win32Exception(1155);
        Assert.Equal(BridgeErrorCodes.SiteNotOpened, (await Assert.ThrowsAsync<BridgeException>(() => sites.OpenAsync("Epson", TestContext.Current.CancellationToken))).Code);
    }

    void ISystemBrowser.Open(Uri page)
    {
        if (_refusal is not null) throw _refusal;
        _opened.Add(page);
    }
}
