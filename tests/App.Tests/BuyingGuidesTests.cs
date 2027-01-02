using PrinterApp.App.Buying;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class BuyingGuidesTests : IDisposable
{
    private const string Black = "#000000", Cyan = "#00FFFF";
    private static readonly CartridgeReferences Nothing = new([], HasAnswered: true);

    private readonly TemporaryFolder _folder = new();
    private readonly Guid _printer = Guid.NewGuid();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Every_cartridge_is_told_even_full_and_the_drum_apart()
    {
        var guide = Guides().Read(_printer, "Brother DCP-L3550CDW",
            [Ink("Toner TN-243BK", Black) with { Kind = PrinterSupplyKind.Toner }, Ink("Waste", []) with { Kind = PrinterSupplyKind.Waste }, Ink("Drum DR-243CL", []) with { Kind = PrinterSupplyKind.Drum }], Nothing);
        Assert.Equal(["TN-243BK"], guide.Cartridges.Select(c => c.Reference));
        Assert.Equal(["DR-243CL"], guide.Drums.Select(c => c.Reference));
        Assert.Equal(new MakerSite("Brother", "DCP-L3550CDW"), guide.Site);
    }

    [Fact]
    public void What_was_written_down_is_found_again_after_a_restart_and_while_the_printer_is_off()
    {
        PrinterSupply[] supplies = [Ink("Black", Black), Ink("Color", Cyan)];
        var key = Guides().Read(_printer, "Canon", supplies, Nothing).Cartridges[0].Key;
        Guides().Note(_printer, supplies, [new(key, "  PG-545\n")]);

        Assert.Equal(["PG-545", null], Guides().Read(_printer, "Canon", supplies, Nothing).Cartridges.Select(c => c.Reference));
        var off = Assert.Single(Guides().Read(_printer, "Canon", [], new([], HasAnswered: false)).Cartridges);
        Assert.Equal(("Black", "PG-545"), (off.Supply.Name, off.Reference));
        Assert.NotNull(off.NotedAt);

        // Also from there, and without the printer.
        Guides().Note(_printer, [], [new(key, " ")]);
        Assert.Empty(Guides().Read(_printer, "Canon", [], Nothing).Cartridges);
    }

    [Fact]
    public void What_the_printer_says_comes_before_what_was_written_down()
    {
        PrinterSupply[] supplies = [Ink("Black", Black)];
        var guides = Guides();
        guides.Note(_printer, supplies, [new(guides.Read(_printer, "HP", supplies, Nothing).Cartridges[0].Key, "HP 1")]);
        var told = Assert.Single(guides.Read(_printer, "HP", supplies, new([new([Black], "HP 62")], HasAnswered: true)).Cartridges);
        Assert.Equal(("HP 62", null), (told.Reference, told.NotedAt));
    }

    [Fact]
    public void A_cartridge_sent_by_a_subscription_has_nothing_to_ask_for()
    {
        var sent = Assert.Single(Guides().Read(_printer, "HP", [Ink("Black", Black)], new([new([Black], "HP 62", IsSubscribed: true)], HasAnswered: true)).Cartridges);
        Assert.True(sent is { IsSubscribed: true, Reference: null });
    }

    [Fact]
    public void Two_cartridges_of_the_same_color_are_kept_apart()
    {
        PrinterSupply[] supplies = [Ink("Photo black", Black), Ink("Black", Black)];
        var guides = Guides();
        var keys = guides.Read(_printer, "Canon", supplies, Nothing).Cartridges.Select(c => c.Key).ToList();
        guides.Note(_printer, supplies, [new(keys[1], "PGI-580")]);
        Assert.Equal([null, "PGI-580"], guides.Read(_printer, "Canon", supplies, Nothing).Cartridges.Select(c => c.Reference));
        Assert.Equal([null, "PGI-580"], guides.Complete(_printer, supplies, new([.. supplies.Select(s => new SupplyToBuy(s, null))], true)).ToBuy.Select(b => b.Reference));
    }

    [Fact]
    public void A_reference_never_goes_to_another_cartridge_of_the_same_color()
    {
        PrinterSupply photo = Ink("Photo black", Black), black = Ink("Black", Black);
        var guides = Guides();
        guides.Note(_printer, [photo, black], [new(guides.Read(_printer, "Canon", [photo, black], Nothing).Cartridges[0].Key, "CLI-581")]);
        Assert.Equal([null, "CLI-581"], guides.Read(_printer, "Canon", [black, photo], Nothing).Cartridges.Select(c => c.Reference));
        Assert.Null(Assert.Single(guides.Read(_printer, "Canon", [black], Nothing).Cartridges).Reference);
    }

    [Fact]
    public void The_only_cartridge_of_a_color_keeps_its_reference_under_another_name()
    {
        var guides = Guides();
        guides.Note(_printer, [Ink("Black", Black)], [new(guides.Read(_printer, "Canon", [Ink("Black", Black)], Nothing).Cartridges[0].Key, "PG-545")]);
        var renamed = Assert.Single(guides.Read(_printer, "Canon", [Ink("Noir", Black)], Nothing).Cartridges);
        Assert.Equal("PG-545", renamed.Reference);
        guides.Note(_printer, [Ink("Noir", Black)], [new(renamed.Key, null)]);
        Assert.Null(Assert.Single(guides.Read(_printer, "Canon", [Ink("Black", Black)], Nothing).Cartridges).Reference);
    }

    [Fact]
    public void A_printer_turned_off_during_the_typing_loses_nothing()
    {
        var guides = Guides();
        var key = guides.Read(_printer, "Canon", [Ink("Black", Black)], Nothing).Cartridges[0].Key;
        guides.Note(_printer, [], [new(key, "PG-545")]);
        Assert.Equal("PG-545", Assert.Single(guides.Read(_printer, "Canon", [], new([], HasAnswered: false)).Cartridges).Reference);
    }

    [Fact]
    public void A_cartridge_that_the_printer_does_not_have_changes_nothing()
    {
        PrinterSupply[] supplies = [Ink("Black", Black)];
        var guides = Guides();
        var key = guides.Read(_printer, "Canon", supplies, Nothing).Cartridges[0].Key;
        var error = Assert.Throws<BridgeException>(() => guides.Note(_printer, supplies, [new(key, "PG-545"), new("Ink#123456:0", "CL-546")]));
        Assert.Equal(BridgeErrorCodes.InvalidRequest, error.Code);
        Assert.Null(guides.Read(_printer, "Canon", supplies, Nothing).Cartridges[0].Reference);
    }

    [Theory]
    [InlineData("  CL - 546 \t XL ", "CL - 546 XL")]
    [InlineData("\0\u0007", null)]
    [InlineData(null, null)]
    [InlineData("1234567890123456789012345678901234567890123", "1234567890123456789012345678901234567890")]
    public void What_was_typed_is_kept_on_one_short_line(string? typed, string? kept) => Assert.Equal(kept, NotedReference.Clean(typed));

    [Theory]
    [InlineData("EPSON XP-4200 Series", "Epson", "XP-4200")]
    [InlineData("Brother HL-L2350DW series", "Brother", "HL-L2350DW")]
    [InlineData("Xerox C405", "Xerox", "C405")]
    [InlineData("Canon TS3300 series", "Canon", "TS3300")]
    [InlineData("HP OfficeJet 5740 series", "HP", "OfficeJet 5740")]
    [InlineData("Hewlett-Packard HP LaserJet 1320", "HP", "LaserJet 1320")]
    [InlineData("Hewlett-Packard LaserJet 1320", "HP", "LaserJet 1320")]
    public void The_model_is_ready_to_be_searched_at_its_maker(string model, string maker, string searched) =>
        Assert.Equal(new MakerSite(maker, searched), MakerSites.Of(model)?.Site);

    [Theory]
    [InlineData("")]
    [InlineData("Printer")]
    [InlineData("Kyocera ECOSYS P2040dn")]
    public void No_page_is_made_up_for_another_maker(string model) => Assert.Null(MakerSites.Of(model));

    private BuyingGuides Guides() => new(new NotedReferences(new DataFolder(_folder.Root), e => Assert.Fail(e.ToString())), TimeProvider.System);

    private static PrinterSupply Ink(string name, params string[] colors) => new(name, PrinterSupplyKind.Ink, colors, 90, PrinterSupplyState.Good);
}
