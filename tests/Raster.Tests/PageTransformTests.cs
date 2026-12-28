namespace PrinterApp.Raster.Tests;

/// <summary>PWG 5102.4, table 9, line by line.</summary>
public sealed class PageTransformTests
{
    [Theory]
    [InlineData(Sides.OneSided, SheetBack.Normal, 1, 1)]
    [InlineData(Sides.OneSided, SheetBack.Flipped, 1, 1)]
    [InlineData(Sides.OneSided, SheetBack.Rotated, 1, 1)]
    [InlineData(Sides.OneSided, SheetBack.ManualTumble, 1, 1)]
    [InlineData(Sides.TwoSidedLongEdge, SheetBack.Flipped, 1, -1)]
    [InlineData(Sides.TwoSidedLongEdge, SheetBack.ManualTumble, 1, 1)]
    [InlineData(Sides.TwoSidedLongEdge, SheetBack.Normal, 1, 1)]
    [InlineData(Sides.TwoSidedLongEdge, SheetBack.Rotated, -1, -1)]
    [InlineData(Sides.TwoSidedShortEdge, SheetBack.Flipped, -1, 1)]
    [InlineData(Sides.TwoSidedShortEdge, SheetBack.ManualTumble, -1, -1)]
    [InlineData(Sides.TwoSidedShortEdge, SheetBack.Normal, 1, 1)]
    [InlineData(Sides.TwoSidedShortEdge, SheetBack.Rotated, 1, 1)]
    public void A_back_follows_table_9_and_a_front_is_never_transformed(Sides sides, SheetBack sheetBack, int crossFeed, int feed)
    {
        Assert.Equal(new PageTransform(crossFeed == -1, feed == -1), PageTransform.For(sides, sheetBack, isBack: true));
        Assert.Equal(default, PageTransform.For(sides, sheetBack, isBack: false));
    }

    [Theory]
    [InlineData("normal", "DM1", SheetBack.Normal)]
    [InlineData("flipped", "DM2", SheetBack.Flipped)]
    [InlineData("rotated", "DM3", SheetBack.Rotated)]
    [InlineData("manual-tumble", "DM4", SheetBack.ManualTumble)]
    public void Both_formats_name_the_same_four_ways(string pwg, string urf, SheetBack expected)
    {
        Assert.Equal(expected, SheetBackKeywords.FromPwg(pwg));
        Assert.Equal(expected, SheetBackKeywords.FromUrf(["W8", "SRGB24", "RS300-600", urf, "V1.4"]));
    }

    [Fact]
    public void Unknown_keywords_give_no_answer()
    {
        Assert.Null(SheetBackKeywords.FromPwg("upside-down"));
        Assert.Null(SheetBackKeywords.FromPwg(null));
        Assert.Null(SheetBackKeywords.FromUrf(["W8", "DM5"]));
    }
}
