namespace PrinterApp.WindowsOcr.Tests;

public sealed class LanguageChoiceTests
{
    [Theory]
    [InlineData("fr", "en-US,fr-FR", "fr-FR")]
    [InlineData("fr-CA", "fr-FR,fr-CA", "fr-CA")]
    [InlineData("fr-CH", "en-US,fr-FR", "fr-FR")]
    [InlineData("fr", "en-US,de-DE", "en-US")]
    [InlineData("fr", "", null)]
    [InlineData("zh-TW", "zh-Hans-CN,zh-Hant-TW", "zh-Hant-TW")]
    [InlineData("zh-CN", "zh-Hant-TW,zh-Hans-CN", "zh-Hans-CN")]
    [InlineData("zh-TW", "en-US,zh-Hans-CN", "zh-Hans-CN")]
    [InlineData("sr-Latn-RS", "sr-Cyrl-RS,sr-Latn-RS", "sr-Latn-RS")]
    public void The_wanted_language_comes_first(string wanted, string installed, string? expected) =>
        Assert.Equal(expected, LanguageChoice.Pick(wanted, installed.Split(',', StringSplitOptions.RemoveEmptyEntries)));

    [Theory]
    [InlineData("fr-FR", true)]
    [InlineData("ko", true)]
    [InlineData("ja", false)]
    [InlineData("zh-Hans-CN", false)]
    public void Some_languages_are_written_without_spaces(string language, bool hasSpaces) =>
        Assert.Equal(hasSpaces, LanguageChoice.HasSpaces(language));

    [Theory]
    [InlineData("Hello", "World", true)]
    [InlineData("請", "求", false)]
    [InlineData("2026", "年", false)]
    [InlineData("は", "OK", false)]
    public void A_foreign_sentence_keeps_its_spaces(string word, string next, bool isSpaced) =>
        Assert.Equal(isSpaced, WordPlaces.IsSpaced(word, next));
}
