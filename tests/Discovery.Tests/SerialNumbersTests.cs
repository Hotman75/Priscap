using PrinterApp.Discovery.Probing;

namespace PrinterApp.Discovery.Tests;

public class SerialNumbersTests
{
    [Theory]
    [InlineData("AB12345", null, "AB12345")]
    [InlineData(null, "MFG:Test;MDL:100;SN: AB12345 ;", "AB12345")]
    [InlineData(null, "MFG:Test;sern:AB12345;", "AB12345")]
    [InlineData("0000000", "SN:AB12345;", "AB12345")]
    public void It_is_read_where_printers_give_it(string? attribute, string? deviceId, string expected) =>
        Assert.Equal(expected, SerialNumbers.Read(attribute, deviceId));

    [Theory]
    [InlineData("12")]
    [InlineData("00000000")]
    [InlineData("0123456789")]
    [InlineData("123456")]
    [InlineData("Not Available")]
    [InlineData("Default string")]
    [InlineData("   ")]
    [InlineData(null)]
    public void A_value_that_many_printers_share_is_ignored(string? text)
    {
        Assert.Null(SerialNumbers.Read(text, null));
        Assert.Null(SerialNumbers.Read(null, $"MFG:Test;SN:{text};"));
    }
}
