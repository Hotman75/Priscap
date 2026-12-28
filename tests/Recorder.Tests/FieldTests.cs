using System.Text;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Tests;

/// <summary>Whatever the way a value is written, it is replaced; and what is not known is not written.</summary>
public sealed class FieldTests
{
    private const string Secret = "Dupont";

    [Theory]
    [InlineData("<a><DeviceLocation><![CDATA[Dupont]]></DeviceLocation></a>")]
    [InlineData("<a><DeviceLocation>Du<![CDATA[pont]]></DeviceLocation></a>")]
    [InlineData("<a><User name=\"Dupont\"/></a>")]
    [InlineData("<a><User Name='Dupont'>1</User></a>")]
    [InlineData("<a><x:User>Dupont</x:User></a>")]
    [InlineData("<a><DeviceLocation unit=\"a>b\">Dupont</DeviceLocation></a>")]
    [InlineData("<a><DeviceLocation>D&#117;pont</DeviceLocation></a>")]
    [InlineData("<a><!-- Dupont --></a>")]
    [InlineData("<a><?owner Dupont?></a>")]
    public void No_way_of_writing_a_private_value_hides_it(string page)
    {
        var recording = Recording.Create([InventedAnswers.Page(page)]);
        foreach (var content in recording.Files.Values)
        {
            Assert.DoesNotContain(Secret, Encoding.UTF8.GetString(content), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("&#117;", Encoding.UTF8.GetString(content), StringComparison.Ordinal);
            Assert.DoesNotContain("pont", Encoding.UTF8.GetString(content), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("requesting-user-name-allowed")]
    [InlineData("requesting-user-name-denied")]
    [InlineData("job-originating-user-name")]
    public void Names_of_users_are_replaced_in_IPP(string attribute)
    {
        var recorded = InventedAnswers.Recorded((attribute, IppValue.Text(IppTag.Name, Secret)));
        Assert.Equal(Secret.Length, recorded[attribute][0].Raw.Length);
        Assert.NotEqual(Secret, recorded[attribute][0].AsText());
    }

    [Fact]
    public void An_unknown_field_is_refused_and_named_and_the_other_answers_are_kept()
    {
        var recording = Recording.Create(
        [
            InventedAnswers.Attributes(("vendor-secret-note", IppValue.Text(IppTag.Text, Secret))),
            InventedAnswers.Page("<a><FavouriteDish>Dupont</FavouriteDish></a>", "/DevMgmt/Element.xml"),
            InventedAnswers.Page("<a><Revision nickname=\"Dupont\">1</Revision></a>", "/DevMgmt/Attribute.xml"),
            InventedAnswers.Page("<a><SetupPin>1234</SetupPin></a>", "/DevMgmt/Pin.xml"),
            InventedAnswers.Page("<a><Revision>1.2</Revision></a>", "/DevMgmt/Known.xml"),
        ]);
        Assert.Equal(["DevMgmt-Known.xml", "index.json"], recording.Files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(
            ["nothing is known about vendor-secret-note", "nothing is known about FavouriteDish", "nothing is known about @nickname", "nothing is known about SetupPin", null],
            recording.Summary.Select(a => a.Problem?.Replace("Body not kept: ", "", StringComparison.Ordinal)));
        var index = Encoding.UTF8.GetString(recording.Files["index.json"]);
        Assert.DoesNotContain(Secret, index, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("1234", index, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<!DOCTYPE a [<!ENTITY e \"Dupont\">]><a><Revision>&e;</Revision></a>")]
    [InlineData("<!DOCTYPE a SYSTEM \"http://127.0.0.1:9/a.dtd\"><a/>")]
    [InlineData("<a><Revision>&unknown;</Revision></a>")]
    [InlineData("<a><Revision>1</a>")]
    [InlineData("Dupont")]
    public void What_is_not_plain_XML_is_refused(string page)
    {
        var recording = Recording.Create([InventedAnswers.Page(page)]);
        Assert.Equal(["index.json"], recording.Files.Keys);
        Assert.Equal("Body not kept: not XML, or damaged", recording.Summary[0].Problem);
    }
}
