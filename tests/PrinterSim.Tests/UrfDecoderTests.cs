using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>Files written by hand: these tests share nothing with the encoder of the application.</summary>
public sealed class UrfDecoderTests
{
    /// <summary>Gray, 4 x 3 pixels, 300 per inch.</summary>
    private static byte[] Header => [8, 0, 1, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 3, 0, 0, 1, 0x2C, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>One line of a run and a copy, then two lines that are white from their second pixel.</summary>
    private static byte[] Lines => [0, 1, 7, 255, 8, 9, 1, 0, 5, 0x80];

    private static byte[] File(byte pages, params byte[][] parts) => [.. "UNIRAST\0"u8, 0, 0, 0, pages, .. parts.SelectMany(p => p)];

    private static byte[] With(byte[] header, int position, byte value)
    {
        header[position] = value;
        return header;
    }

    [Fact]
    public void Runs_copies_white_ends_and_repeated_lines_are_read()
    {
        var page = Assert.Single(UrfDecoder.Decode(File(1, Header, Lines)));
        Assert.Equal((4, 3, 300, 300, 8, 18), (page.Width, page.Height, page.HorizontalResolution, page.VerticalResolution, page.BitsPerPixel, page.ColorSpace));
        Assert.Equal([7, 7, 8, 9, 5, 255, 255, 255, 5, 255, 255, 255], page.Pixels.ToArray());
    }

    [Fact]
    public void Color_pixels_are_read_three_bytes_at_a_time()
    {
        var header = With(With(With(Header, 0, 24), 1, 1), 19, 1);
        var page = Assert.Single(UrfDecoder.Decode(File(1, header, [0, 1, 1, 2, 3, 0, 4, 5, 6, 0x80])));
        Assert.Equal(19, page.ColorSpace);
        Assert.Equal([1, 2, 3, 1, 2, 3, 4, 5, 6, 255, 255, 255], page.Pixels.ToArray());
    }

    [Fact]
    public void An_unknown_number_of_pages_is_accepted_and_a_wrong_one_is_not()
    {
        Assert.Equal(2, UrfDecoder.Decode(File(0, Header, Lines, Header, Lines)).Count);
        Assert.Equal(2, UrfDecoder.Decode(File(2, Header, Lines, Header, Lines)).Count);
        Assert.Throws<InvalidDocumentException>(() => UrfDecoder.Decode(File(3, Header, Lines, Header, Lines)));
        Assert.Throws<InvalidDocumentException>(() => UrfDecoder.Decode(File(0)));
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "another signature", [.. "UNIRAST1"u8, 0, 0, 0, 1, .. Header, .. Lines] },
        { "short file header", [.. "UNIRAST\0"u8, 0, 0] },
        { "short page header", File(1, Header[..20]) },
        { "unknown color space", File(1, With(Header, 1, 2), Lines) },
        { "color space and size that disagree", File(1, With(Header, 0, 24), Lines) },
        { "unknown sides", File(1, With(Header, 2, 4), Lines) },
        { "unknown quality", File(1, With(Header, 3, 1), Lines) },
        { "no width", File(1, With(Header, 15, 0), Lines) },
        { "no resolution", File(1, With(With(Header, 22, 0), 23, 0), Lines) },
        { "huge page", File(1, With(With(Header, 12, 255), 16, 255), Lines) },
        { "missing line", File(1, Header, Lines[..6]) },
        { "cut line", File(1, Header, Lines[..5]) },
        { "too many lines", File(1, Header, [3, 0x80]) },
        { "line too long", File(1, Header, [2, 4, 7]) },
        { "bytes after the page", File(1, Header, Lines, [0]) },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void A_damaged_file_is_refused(string reason, byte[] file)
    {
        Assert.NotEmpty(reason);
        Assert.Throws<InvalidDocumentException>(() => UrfDecoder.Decode(file));
    }
}
