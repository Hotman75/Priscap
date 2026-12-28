using System.Buffers.Binary;
using System.Text.Json;
using PrinterApp.Recorder.Privacy;
using PrinterApp.Recorder.Usage;
using PrinterApp.Tests;

namespace PrinterApp.Recorder.Tests;

/// <summary>The recordings of the repository are public.</summary>
public sealed class FixturePrivacyTests
{
    private static readonly string Folder = Path.Combine(SourceTree.Root, "tests", "Fixtures");

    private static IEnumerable<string> Files(string pattern) => Directory.EnumerateFiles(Folder, pattern, SearchOption.AllDirectories);

    [Fact]
    public void The_fixtures_hold_nothing_private()
    {
        // All together: the name of a printer is compared with its model, which is in another file.
        List<string> texts = [];
        List<Field> fields = [];
        foreach (var file in Files("*"))
        {
            var content = File.ReadAllBytes(file);
            fields.AddRange(Path.GetExtension(file) switch
            {
                ".ipp" => IppFields.Read(content),
                ".xml" => XmlFields.Read(content),
                ".json" => JsonFields(content),
                _ => [],
            });
            // The pictures are drawn by the tests, and their compressed bytes look like anything.
            if (Path.GetExtension(file) is not (".ipp" or ".png")) texts.Add(ByteText.FromBytes(content));
            texts.Add(Path.GetFileName(file));
        }
        Assert.NotEmpty(texts);
        Assert.NotEmpty(fields);
        Assert.Empty(PrivacyCheck.Find(texts, fields, PrivateFinder.Models(fields), FictitiousShape.Is));
    }

    /// <summary>A picture may carry the name of a person or a place next to its pixels.</summary>
    [Fact]
    public void The_pictures_hold_only_pixels()
    {
        Assert.NotEmpty(Files("*.png"));
        foreach (var file in Files("*.png"))
            Assert.All(PngParts(File.ReadAllBytes(file)), part => Assert.Contains(part, new[] { "IHDR", "PLTE", "tRNS", "pHYs", "sRGB", "gAMA", "sBIT", "iCCP", "IDAT", "IEND" }));
    }

    private static IEnumerable<string> PngParts(byte[] content)
    {
        for (var at = 8; at < content.Length;)
        {
            yield return ByteText.FromBytes(content.AsSpan(at + 4, 4).ToArray());
            at += 12 + BinaryPrimitives.ReadInt32BigEndian(content.AsSpan(at));
        }
    }

    /// <summary>Otherwise a new recording of the same printer would be refused.</summary>
    [Fact]
    public void Every_field_of_the_fixtures_is_known()
    {
        Assert.Empty(FieldClassifier.Unknown(Files("*.xml").SelectMany(f => XmlFields.Read(File.ReadAllBytes(f)))));
        Assert.Empty(FieldClassifier.Unknown(Files("*.json").SelectMany(f => JsonFields(File.ReadAllBytes(f)))));
    }

    [Fact]
    public void The_fixtures_do_not_tell_how_the_printer_was_used()
    {
        foreach (var file in Files("*.xml"))
        {
            var content = ByteText.FromBytes(File.ReadAllBytes(file));
            Assert.True(content == XmlUsage.Neutralize(content), file);
        }
        foreach (var file in Files("printer-attributes*.json"))
        {
            using var attributes = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var attribute in attributes.RootElement.EnumerateObject())
            {
                if (attribute.Name.EndsWith("-date-time", StringComparison.Ordinal) || attribute.Name == "printer-current-time")
                    Assert.Equal(UsageRules.Day + UsageRules.Midnight, attribute.Value[0].GetString());
                else if (attribute.Name.EndsWith("-change-time", StringComparison.Ordinal))
                    Assert.Contains(attribute.Value[0].GetInt32(), new[] { 0, UsageRules.Count });
            }
            Assert.Equal(UsageRules.UpTime, attributes.RootElement.GetProperty("printer-up-time")[0].GetInt32());
        }
    }

    [Theory]
    [InlineData("a4:b5:c6:d7:e8:f9")]
    [InlineData("A4B5C6D7E8F9")]
    [InlineData("BRWA4B5C6D7E8F9")]
    [InlineData("http://192.168.1.20/")]
    [InlineData("http://203.0.113.7:631/")]
    [InlineData("ipp://bureau-dupont.local:631/ipp/print")]
    [InlineData("http://server.dupont.example/")]
    [InlineData("EPSOND7E8F9.local")]
    [InlineData("[fe80::1234:5678]")]
    [InlineData("2a01:cb00:1:2:3:4:5:6")]
    [InlineData("Serial Number: TH5AB1C2D3")]
    [InlineData("<dd:SerialNumber>TH5AB1C2D3</dd:SerialNumber>")]
    [InlineData("MDL:x;SN:TH5AB1C2D3;S:0;")]
    [InlineData("1c852a4d-b800-1f08-abcd-a4b5c6d7e8f9")]
    [InlineData("HP Officejet [D7E8F9]")]
    [InlineData("HPD7E8F9.local")]
    [InlineData("\"printer-wifi-ssid\": [\"Livebox\"]")]
    [InlineData("someone@example.net")]
    [InlineData("<Latitude>48.8584</Latitude>")]
    [InlineData("<ConsumableID>8F3A77B1C0D94E52</ConsumableID>")]
    public void The_check_sees_a_real_value(string text) => Assert.NotEmpty(Check(text));

    [Theory]
    [InlineData("http://192.0.2.10/ and 127.0.0.1")]
    [InlineData("[2001:db8::1] and [::1]")]
    [InlineData("http://www.hp.com/schemas and http://www.w3.org/2001/XMLSchema")]
    [InlineData("02:00:00:00:00:05, 020000000005, HP000005")]
    [InlineData("<dd:SerialNumber>XX000000000000</dd:SerialNumber>")]
    [InlineData("<Latitude>NaN</Latitude>")]
    [InlineData("2026-12-26T12:06:23")]
    [InlineData("1.3.6.1.4.1.11.2.3")]
    public void The_check_accepts_a_fictitious_value(string text) => Assert.Empty(Check(text));

    private static IReadOnlyList<string> Check(string text) =>
        PrivacyCheck.Find([text], text.StartsWith('<') ? XmlFields.Read(ByteText.ToBytes(text)) : [], [], FictitiousShape.Is);

    private static List<Field> JsonFields(byte[] content)
    {
        using var document = JsonDocument.Parse(content);
        return [.. document.RootElement.EnumerateObject().SelectMany(a => Strings(a.Value).Where(v => v.Length > 0)
            .Select(v => new Field(a.Name, ByteText.FromReadable(v), FieldOrigin.Ipp)))];
    }

    private static IEnumerable<string> Strings(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().SelectMany(Strings),
        JsonValueKind.Object => value.EnumerateObject().SelectMany(p => Strings(p.Value)),
        _ => [],
    };
}
