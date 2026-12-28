using System.Net;
using System.Text;
using System.Text.Json;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim;
using PrinterApp.Recorder.Privacy;
using PrinterApp.Recorder.Reading;
using PrinterApp.Tests;

namespace PrinterApp.Recorder.Tests;

public sealed class RecordingTests
{
    private static async Task<IReadOnlyList<Answer>> ReadAsync(int port)
    {
        var printer = new PrinterAddress(IPAddress.Loopback, port, port, port);
        using var http = ReadOnlyGuard.CreateClient(printer);
        return await new PrinterReader(http, printer).ReadAsync(["/DevMgmt/Other.xml"], TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Nothing_private_is_left_in_what_is_written()
    {
        using var printer = new InventedPrinter();
        var recording = Recording.Create(await ReadAsync(printer.Port));
        foreach (var (name, content) in recording.Files)
        {
            foreach (var text in new[] { Encoding.UTF8.GetString(content), Encoding.Latin1.GetString(content) })
                Assert.All(InventedPrinter.Secrets, s => Assert.DoesNotContain(s, text, StringComparison.OrdinalIgnoreCase));
            Assert.False(content.AsSpan().IndexOf(Convert.FromHexString(InventedPrinter.Mac)) >= 0, name);
            Assert.DoesNotContain("private-session", Encoding.UTF8.GetString(content), StringComparison.Ordinal);
            Assert.DoesNotContain("zoe@", Encoding.UTF8.GetString(content), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Everything_else_is_kept()
    {
        using var printer = new InventedPrinter();
        var recording = Recording.Create(await ReadAsync(printer.Port));
        var files = recording.Files;
        Assert.Equal(["Body not kept: compressed", "Body not kept: not a text"],
            recording.Summary.Where(a => a.Status == 200 && a.Problem is not null).Select(a => a.Problem!).Order(StringComparer.Ordinal));

        var adapters = Encoding.UTF8.GetString(files["IoMgmt-Adapters.xml"]);
        foreach (var kept in new[] { "<dd:Name>Wifi0</dd:Name>", "255.255.255.0", "1.3.6.1.4.1.11.2", "Invented 1000 [", "192.0.2.10", "2001:db8::1" })
            Assert.Contains(kept, adapters, StringComparison.Ordinal);
        Assert.Contains("<level>28</level>", Encoding.UTF8.GetString(files["DevMgmt-ConsumableConfigDyn.xml"]), StringComparison.Ordinal);
        Assert.Contains("<SerialNumber>12</SerialNumber><n>12</n>", Encoding.UTF8.GetString(files["eSCL-ScannerCapabilities.xml"]), StringComparison.Ordinal);

        using var index = JsonDocument.Parse(files["index.json"]);
        var entries = index.RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("path").GetString()!);
        Assert.Equal(404, entries["/DevMgmt/Other.xml"].GetProperty("status").GetInt32());
        Assert.Contains("HP HTTP Server; Invented; Serial Number: XX00", entries["/IoMgmt/Adapters"].GetProperty("headers").GetProperty("Server").GetString(), StringComparison.Ordinal);
        Assert.Equal("Body not kept: compressed", entries["/DevMgmt/ProductStatusDyn.xml"].GetProperty("problem").GetString());
        Assert.Equal("Body not kept: not a text", entries["/DevMgmt/MediaCap.xml"].GetProperty("problem").GetString());
    }

    [Fact]
    public async Task The_binary_answer_stays_valid_and_only_addresses_change_length()
    {
        using var printer = new InventedPrinter();
        var before = IppReader.Read(InventedPrinter.Attributes).Group(IppTag.PrinterAttributes);
        var after = IppReader.Read(Recording.Create(await ReadAsync(printer.Port)).Files["printer-attributes.ipp"]).Group(IppTag.PrinterAttributes);
        Assert.Equal(before.Select(a => a.Name), after.Select(a => a.Name));
        foreach (var (name, values) in before.Where(a => a.Name != "printer-uri-supported"))
            Assert.Equal(values.Select(v => (v.Tag, v.Raw.Length)), after[name].Select(v => (v.Tag, v.Raw.Length)));

        Assert.Equal(["ipp://192.0.2.10/ipp/print", "ipp://[2001:db8::1]/ipp/print"], after["printer-uri-supported"].Select(v => v.ToString()));
        Assert.Equal("HP Invented 1000", after["printer-make-and-model"][0].AsText());
        Assert.Equal("Test-NetworkTest"[..10], after["printer-wifi-ssid"][0].AsText()); // ten bytes in UTF-8
        Assert.Equal(3, after["printer-state"][0].AsInteger());
    }

    [Fact]
    public async Task The_same_value_becomes_the_same_everywhere()
    {
        using var printer = new InventedPrinter();
        var files = Recording.Create(await ReadAsync(printer.Port)).Files;
        var name = IppReader.Read(files["printer-attributes.ipp"]).Group(IppTag.PrinterAttributes)["printer-name"][0].AsText()!;
        var adapters = Encoding.UTF8.GetString(files["IoMgmt-Adapters.xml"]);
        var mac = adapters.Split("MacAddress>")[1][..12];
        Assert.Equal($"HP{mac[6..]}", name);
        Assert.Contains($"[{mac[6..]}]", adapters, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_readings_reach_the_printer()
    {
        using var printer = new InventedPrinter();
        await ReadAsync(printer.Port);
        var post = Assert.Single(printer.Requests, r => r.Method != "GET");
        Assert.Equal(("POST", "/ipp/print", (ushort)0x000B), (post.Method, post.Path, IppReader.ReadHeader(post.Body.Span).Code));
        Assert.All(printer.Requests, r => Assert.True(r == post || r.Body.IsEmpty));
    }

    [Fact]
    public async Task A_damaged_binary_answer_is_not_kept()
    {
        using var printer = new InventedPrinter(isDamaged: true);
        var recording = Recording.Create(await ReadAsync(printer.Port));
        Assert.DoesNotContain("printer-attributes.ipp", recording.Files.Keys);
        Assert.Contains("damaged IPP", Encoding.UTF8.GetString(recording.Files["index.json"]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_looks_fictitious_is_replaced_like_the_rest()
    {
        using var simulator = new Simulator(SimulatorPorts.Free);
        await simulator.StartAsync();
        var answers = await ReadAsync(simulator.Hp.Port);
        var recording = Recording.Create(answers);
        Assert.Empty(recording.Summary.Where(a => a.Status == 200 && a.Problem is not null).Select(a => $"{a.Path} {a.Problem}"));
        // The simulated printer replays invented values: nothing proves to the recorder that they are.
        Assert.True(recording.Replaced > 0);
        Assert.Equal(IppReader.Read(answers[0].Body).Group(IppTag.PrinterAttributes).Select(a => a.Name),
            IppReader.Read(recording.Files["printer-attributes.ipp"]).Group(IppTag.PrinterAttributes).Select(a => a.Name));
        Assert.True(recording.Files.Count > 15);
        Assert.Empty(simulator.Hp.PrintQueue!.Jobs);
    }

    [Fact]
    public async Task A_recording_is_written_only_into_an_empty_folder()
    {
        using var printer = new InventedPrinter();
        using var folder = new TemporaryFolder();
        var recording = Recording.Create(await ReadAsync(printer.Port));
        recording.Write(folder["new"]);
        Assert.Equal(recording.Files.Count, Directory.GetFiles(folder["new"]).Length);
        Assert.Throws<IOException>(() => recording.Write(folder["new"]));
    }

    [Fact]
    public void The_last_check_refuses_a_value_that_is_left_and_does_not_show_it()
    {
        const string text = $"<a>{InventedPrinter.Serial}</a>";
        var anonymizer = new Anonymizer(new([(PrivateKind.Serial, InventedPrinter.Serial)]));
        PrivacyCheck.Require(anonymizer, [anonymizer.Clean(text)], [], []);
        // Written in a way that is not looked for, but that anyone can read.
        Assert.Throws<PrivateDataException>(() => PrivacyCheck.Require(anonymizer, ["<a>&#84;H5AB1C2D3</a>"], [], []));
        var error = Assert.Throws<PrivateDataException>(() => PrivacyCheck.Require(anonymizer, [text], [], []));
        Assert.DoesNotContain(InventedPrinter.Serial, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("printer.local", "out")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1", "out", "--path", "/reset")]
    [InlineData("127.0.0.1", "out", "--path", "/a.xml?b=1")]
    [InlineData("127.0.0.1", "out", "--ipp-port", "0")]
    [InlineData("127.0.0.1", "out", "--unknown", "1")]
    public void A_wrong_command_line_is_refused(params string[] arguments) =>
        Assert.Throws<ArgumentException>(() => RecorderOptions.Parse(arguments));
}
