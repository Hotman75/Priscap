using System.Text.Json;
using PrinterApp.Updates.Tests.Tools;

namespace PrinterApp.Updates.Tests;

public sealed class ReleaseReaderTests
{
    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("0.10.0", "0.9.0", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1.0", "0.2.0", false)]
    [InlineData("0.2.0-beta", "0.1.0", false)]
    [InlineData("0.2", "0.1.0", false)]
    public void A_version_is_newer_by_its_numbers(string candidate, string current, bool isNewer) =>
        Assert.Equal(isNewer, ReleaseVersion.IsNewer(candidate, current));

    [Fact]
    public void A_release_tells_its_package_its_signature_and_its_news()
    {
        using var server = new ReleaseServer();
        var release = ReleaseReader.Read(server.Describe(), ReleaseServer.Product);
        Assert.NotNull(release);
        Assert.Equal(("0.2.0", server.Name, server.Package.Length), (release.Version, release.PackageName, release.Size));
        Assert.Equal(["Faster."], release.Notes.English);
        Assert.Equal(["Plus rapide."], release.Notes.French);
    }

    [Theory]
    [InlineData("""{ "tag_name": "v0.2.0", "assets": [] }""")]
    [InlineData("""{ "tag_name": "nightly", "assets": [] }""")]
    public void A_release_without_a_package_offers_nothing(string json) => Assert.Null(ReleaseReader.Read(json, ReleaseServer.Product));

    [Theory]
    [InlineData("[]")]
    [InlineData("""{ "message": "Not a release" }""")]
    [InlineData("<html>")]
    public void Anything_else_is_not_a_release(string text) =>
        Assert.ThrowsAny<JsonException>(() => ReleaseReader.Read(text, ReleaseServer.Product));

    [Fact]
    public void News_in_one_language_serve_for_both()
    {
        var notes = ReleaseNotes.Parse("Intro\r\n* **Bold** [link](https://example.org) `code`\r\n");
        Assert.Equal(["Bold link code"], notes.English);
        Assert.Equal(notes.English, notes.French);
    }
}
