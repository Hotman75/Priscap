using PrinterApp.Devices.Capabilities;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Tests;

/// <summary>The four choices of color: what is sent for each, and how sure it is.</summary>
public sealed class ColorRecipeTests : PrintingTest
{
    [Theory]
    [InlineData(PrintColor.Color, "color", "image/pwg-raster", "stationery", RecipeEvidence.Announced)]
    [InlineData(PrintColor.BlackAndWhite, "process-monochrome", "image/pwg-raster", "stationery", RecipeEvidence.Announced)]
    [InlineData(PrintColor.BlackInkOnly, "monochrome", "image/pwg-raster", "stationery", RecipeEvidence.Reported)]
    [InlineData(PrintColor.ColorInksOnly, "monochrome", "image/jpeg", null, RecipeEvidence.Reported)]
    public async Task Each_choice_sends_its_own_recipe(PrintColor color, string mode, string format, string? paperType, RecipeEvidence evidence)
    {
        using var document = new ColoredDocument(1);
        var recipe = RecipeBuilder.Build(new() { Color = color }, ModelTrials.Complete(await CapabilitiesAsync("hp"), "HP Officejet 5740 series [ABC123]"))!;
        Assert.Equal(evidence, recipe.Color.Evidence);
        Assert.Equal(PrintResult.Completed, (await PrintAsync("hp", document, recipe)).Result);

        var received = Assert.Single(Received("hp"));
        Assert.Equal(format, received.Format);
        Assert.Equal(mode, received.Attributes["print-color-mode"][0].AsText());
        var paper = received.Attributes["media-col"][0].Members!;
        Assert.Equal(paperType, paper.Contains("media-type") ? paper["media-type"][0].AsText() : null);
    }

    [Theory]
    [InlineData("HP Officejet 5740", RecipeEvidence.Reported)]
    [InlineData("HP Officejet 57400", RecipeEvidence.Unverified)]
    [InlineData("HP Officejet 5742 series", RecipeEvidence.Unverified)]
    [InlineData(null, RecipeEvidence.Unverified)]
    public async Task Nothing_is_claimed_for_another_model(string? model, RecipeEvidence expected)
    {
        var recipes = ColorRecipes.For(ModelTrials.Complete(await CapabilitiesAsync("hp"), model));
        Assert.Equal(expected, recipes.Single(r => r.Color == PrintColor.BlackInkOnly).Evidence);
    }

    [Theory]
    [InlineData(CapabilityEvidence.Measured, true)]
    [InlineData(CapabilityEvidence.Refuted, false)]
    public async Task A_trial_on_the_printer_itself_wins(CapabilityEvidence evidence, bool isOffered)
    {
        var trial = new Capability(CapabilityIds.PrintBlackInkOnly, ["yes"], CapabilitySource.Measurement, evidence, DateTimeOffset.UnixEpoch);
        var recipes = ColorRecipes.For(ModelTrials.Complete((await CapabilitiesAsync("hp")).With(trial), "HP Officejet 5740"));
        Assert.Equal(isOffered ? RecipeEvidence.Measured : null, recipes.SingleOrDefault(r => r.Color == PrintColor.BlackInkOnly)?.Evidence);
    }

    [Fact]
    public async Task Black_ink_alone_is_no_longer_proven_on_other_paper()
    {
        var printer = ModelTrials.Complete(await CapabilitiesAsync("hp"), "HP Officejet 5740");
        var recipe = RecipeBuilder.Build(new() { Color = PrintColor.BlackInkOnly, Paper = PaperChoice.A4 with { Type = "photographic-glossy" } }, printer)!;
        Assert.Equal(RecipeEvidence.Unverified, recipe.Color.Evidence);
    }
}
