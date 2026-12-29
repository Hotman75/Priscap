using PrinterApp.Tests;
using PrinterApp.Updates.Tests.Tools;

namespace PrinterApp.Updates.Tests;

public sealed class UpdateClientTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly ReleaseServer _server = new();
    private readonly UpdateClient _client;

    public UpdateClientTests() => _client = new(_server.Feed);

    private string Target => Path.Combine(_folder.Root, "package.zip");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task DownloadAsync()
    {
        var release = await _client.ReadLatestAsync(Token);
        await _client.DownloadAsync(release!, Target, _ => { }, Token);
    }

    [Fact]
    public async Task The_published_package_is_received()
    {
        await DownloadAsync();
        Assert.Equal(_server.Package, await File.ReadAllBytesAsync(Target, Token));
    }

    [Fact]
    public async Task The_server_is_only_told_the_name_of_the_app()
    {
        await _client.ReadLatestAsync(Token);
        var request = Assert.Single(_server.Requests);
        Assert.Contains($"User-Agent: {ReleaseServer.Product}\r\n", request, StringComparison.Ordinal);
        Assert.DoesNotContain("Cookie", request, StringComparison.Ordinal);
        Assert.DoesNotContain(Environment.MachineName, request, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_changed_package_is_refused_and_deleted()
    {
        _server.Package[^1] ^= 1;
        await Assert.ThrowsAsync<UntrustedPackageException>(DownloadAsync);
        Assert.False(File.Exists(Target));
    }

    [Fact]
    public async Task An_older_package_cannot_pass_for_a_newer_one()
    {
        _server.Signature = _server.Sign($"{ReleaseServer.Product}-0.0.9-win-x64-portable.zip", _server.Package);
        await Assert.ThrowsAsync<UntrustedPackageException>(DownloadAsync);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 !")]
    [InlineData("AAAA")]
    public async Task A_package_without_a_good_signature_is_refused(string signature)
    {
        _server.Signature = signature;
        await Assert.ThrowsAsync<UntrustedPackageException>(DownloadAsync);
        Assert.False(File.Exists(Target));
    }

    [Fact]
    public async Task A_package_longer_than_announced_is_refused()
    {
        var release = await _client.ReadLatestAsync(Token);
        await Assert.ThrowsAsync<UntrustedPackageException>(() => _client.DownloadAsync(release! with { Size = 10 }, Target, _ => { }, Token));
        Assert.False(File.Exists(Target));
    }

    [Fact]
    public async Task Nothing_published_is_not_a_failure()
    {
        _server.Status = 404;
        Assert.Null(await _client.ReadLatestAsync(Token));
    }

    [Fact]
    public async Task A_refusal_of_the_server_is_a_failure()
    {
        _server.Status = 403;
        await Assert.ThrowsAsync<HttpRequestException>(() => _client.ReadLatestAsync(Token));
    }

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
        _folder.Dispose();
    }
}
