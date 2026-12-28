using PrinterApp.Recorder.Privacy;

namespace PrinterApp.Recorder.Tests;

/// <summary>Real values that look like the fictitious ones.</summary>
public sealed class LookalikeTests
{
    [Theory]
    [InlineData("SerialNumber", "0000012A")]
    [InlineData("SerialNumber", "XX00000001")]
    [InlineData("ServiceID", "0123")]
    [InlineData("ConsumableID", "0000000000000005")]
    [InlineData("MacAddress", "0000000A1B2C")]
    [InlineData("MacAddress", "02:00:00:00:00:01")]
    [InlineData("MacAddress", "020000000001")]
    [InlineData("UUID", "00000000-0000-4000-8000-000000000001")]
    [InlineData("DeviceLocation", "001")]
    [InlineData("SSID", "Test-Network")]
    public void They_are_replaced(string field, string value)
    {
        var page = InventedAnswers.Recorded($"<a><{field}>{value}</{field}></a>");
        Assert.DoesNotContain($">{value}<", page, StringComparison.OrdinalIgnoreCase);
        Assert.Equal($"<a><{field}>{value}</{field}></a>".Length, page.Length);
    }

    [Theory]
    [InlineData("SerialNumber", "0000012A")]
    [InlineData("ServiceID", "0123")]
    [InlineData("MacAddress", "02:00:00:00:00:77")]
    public void The_last_check_only_accepts_what_the_recording_made(string field, string value)
    {
        var anonymizer = new Anonymizer(new([(PrivateKind.Serial, InventedPrinter.Serial)]));
        Field[] left = [new(field, value, FieldOrigin.XmlElement)];
        Assert.Equal([field], PrivacyCheck.FieldsLeft(anonymizer, left, []));
        Assert.Throws<PrivateDataException>(() => PrivacyCheck.Require(anonymizer, [], left, []));

        Field[] made = [new("SerialNumber", anonymizer.Clean(InventedPrinter.Serial), FieldOrigin.XmlElement)];
        Assert.Empty(PrivacyCheck.FieldsLeft(anonymizer, made, []));
    }
}
