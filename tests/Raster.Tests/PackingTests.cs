namespace PrinterApp.Raster.Tests;

/// <summary>The compressed lines, against bytes worked out by hand.</summary>
public sealed class PackingTests
{
    [Fact]
    public void The_color_example_of_the_standard_gives_its_87_bytes()
    {
        // PWG 5102.4, section 4.4.2: w white, y yellow, b blue, g green, r red.
        string[] lines = ["wyyywwww", "ybywwwgw", "yywwwggg", "yyywwwgw", "wyyywwww", "wwwwwwww", "rrrrrrrr", "rrrrrrrr"];
        var pixels = lines.SelectMany(l => l).SelectMany<char, byte>(c => c switch
        {
            'w' => [255, 255, 255], 'y' => [255, 255, 0], 'b' => [0, 0, 255], 'g' => [0, 255, 0], _ => [255, 0, 0],
        }).ToArray();

        var expected = Convert.FromHexString(string.Concat(
            "00", "00FFFFFF", "02FFFF00", "03FFFFFF",
            "00", "FEFFFF000000FFFFFF00", "02FFFFFF", "FF00FF00FFFFFF",
            "00", "01FFFF00", "02FFFFFF", "0200FF00",
            "00", "02FFFF00", "02FFFFFF", "FF00FF00FFFFFF",
            "00", "00FFFFFF", "02FFFF00", "03FFFFFF",
            "00", "07FFFFFF",
            "01", "07FF0000"));
        Assert.Equal(87, expected.Length);
        Assert.Equal(expected, Pages.PwgBitmap(8, 8, RasterColorSpace.Srgb, pixels));
    }

    [Theory]
    [InlineData(1, "0005")]
    [InlineData(2, "0105")]
    [InlineData(127, "7E05")]
    [InlineData(128, "7F05")]
    [InlineData(129, "7F050005")]
    [InlineData(130, "7F050105")]
    [InlineData(257, "7F057F050005")]
    public void Equal_pixels_are_cut_every_128(int width, string expected)
    {
        var line = Enumerable.Repeat((byte)5, width).ToArray();
        Assert.Equal("00" + expected, Convert.ToHexString(Pages.PwgBitmap(width, 1, RasterColorSpace.Sgray, line)));
        var color = line.SelectMany(p => new byte[] { p, 6, 7 }).ToArray();
        Assert.Equal("00" + expected.Replace("05", "050607", StringComparison.Ordinal), Convert.ToHexString(Pages.PwgBitmap(width, 1, RasterColorSpace.Srgb, color)));
    }

    [Theory]
    [InlineData(2, new[] { 2 })]
    [InlineData(127, new[] { 127 })]
    [InlineData(128, new[] { 128 })]
    [InlineData(129, new[] { 128, 1 })]
    [InlineData(130, new[] { 128, 2 })]
    [InlineData(257, new[] { 128, 128, 1 })]
    public void Different_pixels_are_cut_every_128(int width, int[] groups)
    {
        var line = Enumerable.Range(0, width).Select(x => (byte)x).ToArray();
        var expected = new List<byte> { 0 };
        var x = 0;
        foreach (var group in groups)
        {
            expected.Add((byte)(group == 1 ? 0 : 257 - group));
            expected.AddRange(line.Skip(x).Take(group));
            x += group;
        }
        Assert.Equal(expected, Pages.PwgBitmap(width, 1, RasterColorSpace.Black, line));
    }

    [Fact]
    public void A_single_pixel_before_a_run_is_a_run_of_one() =>
        Assert.Equal([0, 0, 1, 1, 2, 0, 3, 1, 4], Pages.PwgBitmap(6, 1, RasterColorSpace.Sgray, [1, 2, 2, 3, 4, 4]));

    [Fact]
    public void Color_pixels_that_share_bytes_are_not_equal_pixels() => // the bytes 1 1 1 1 cross a border
        Assert.Equal([0, 254, 9, 1, 1, 1, 1, 9, 9, 1, 2], Pages.PwgBitmap(3, 1, RasterColorSpace.Srgb, [9, 1, 1, 1, 1, 9, 9, 1, 2]));

    [Theory]
    [InlineData(255, "FE05")]
    [InlineData(256, "FF05")]
    [InlineData(257, "FF05", "0005")]
    [InlineData(513, "FF05", "FF05", "0005")]
    public void Equal_lines_are_cut_every_256(int height, params string[] groups)
    {
        var expected = string.Concat(groups.Select(g => g[..2] + "00" + g[2..]));
        Assert.Equal(expected, Convert.ToHexString(Pages.PwgBitmap(1, height, RasterColorSpace.Sgray, Enumerable.Repeat((byte)5, height).ToArray())));
    }
}
