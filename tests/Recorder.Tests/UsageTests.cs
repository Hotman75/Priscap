using System.Text;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Tests;

/// <summary>How much, when and where the printer is used.</summary>
public sealed class UsageTests
{
    [Fact]
    public void Usage_data_is_neutral_in_the_pages()
    {
        const string page = """
            <u:ProductUsageDyn>
              <dd:Version><dd:Revision>1.2</dd:Revision><dd:Date>2012-02-15</dd:Date></dd:Version>
              <dd:TotalImpressions PEID="5082">1234</dd:TotalImpressions><dd:DuplexSheets>0</dd:DuplexSheets>
              <dd:ConsumableRawPercentageLevelRemaining>87</dd:ConsumableRawPercentageLevelRemaining>
              <dd:DeviceLanguage>fr</dd:DeviceLanguage><CountryAndRegionName>france</CountryAndRegionName>
              <dd:TimeStamp>2024-03-04T05:06:07</dd:TimeStamp><dd:Date><![CDATA[2015-10-06]]></dd:Date>
            </u:ProductUsageDyn>
            """;
        Assert.Equal(
            page.Replace(">1234<", ">100<", StringComparison.Ordinal).Replace(">87<", ">90<", StringComparison.Ordinal)
                .Replace(">fr<", ">en<", StringComparison.Ordinal).Replace(">france<", ">unitedStates<", StringComparison.Ordinal)
                .Replace("2024-03-04T05:06:07", "2000-01-01T00:00:00", StringComparison.Ordinal).Replace("2015-10-06", "2000-01-01", StringComparison.Ordinal),
            InventedAnswers.Recorded(page));
    }

    [Fact]
    public void Usage_data_is_neutral_in_IPP()
    {
        var french = "Prête"u8.ToArray();
        var recorded = InventedAnswers.Recorded(
            ("printer-up-time", IppValue.Integer(711)),
            ("printer-impressions-completed", IppValue.Integer(4321)),
            ("printer-state-change-time", IppValue.Integer(0)),
            ("printer-current-time", IppValue.FromRaw(IppTag.DateTime, new byte[] { 0x07, 0xEA, 12, 26, 13, 6, 23, 0, (byte)'+', 1, 0 })),
            ("natural-language-configured", IppValue.Text(IppTag.NaturalLanguage, "fr-fr")),
            ("printer-make-and-model", IppValue.FromRaw(IppTag.TextWithLanguage, (byte[])[0, 2, .. "fr"u8, 0, (byte)french.Length, .. french])),
            ("copies-supported", IppValue.Integer(99)));
        Assert.Equal(1000, recorded["printer-up-time"][0].AsInteger());
        Assert.Equal(100, recorded["printer-impressions-completed"][0].AsInteger());
        Assert.Equal(0, recorded["printer-state-change-time"][0].AsInteger());
        Assert.Equal(new byte[] { 0x07, 0xD0, 1, 1, 0, 0, 0, 0, (byte)'+', 0, 0 }, recorded["printer-current-time"][0].Raw.ToArray());
        Assert.Equal("en", recorded["natural-language-configured"][0].AsText());
        Assert.Contains("en", Encoding.UTF8.GetString(recorded["printer-make-and-model"][0].Raw.Span[..4]), StringComparison.Ordinal);
        Assert.Equal(99, recorded["copies-supported"][0].AsInteger());
    }
}
