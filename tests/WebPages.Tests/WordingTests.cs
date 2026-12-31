namespace PrinterApp.WebPages.Tests;

public sealed class WordingTests
{
    [Theory]
    [InlineData("fr-FR", "Champ")]
    [InlineData("FR", "Champ")]
    [InlineData("en-US", "Field")]
    [InlineData("frr-DE", "Field")]
    [InlineData("ja", "Field")]
    public void Speaks_the_language_of_the_page(string language, string field) =>
        Assert.Equal(field, WebPageWording.For(language).UnnamedField);
}
