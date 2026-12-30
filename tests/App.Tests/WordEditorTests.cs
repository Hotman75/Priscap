using PrinterApp.App.Tests.Tools;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Editing;
using PrinterApp.Imaging;
using PrinterApp.Tests;
using PrinterApp.TextEdit.Tests.Tools;

namespace PrinterApp.App.Tests;

public sealed class WordEditorTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SemaphoreSlim _drawing = new(1);
    private readonly ContentStore _content = new();
    private readonly MemoryStream _scan = new();
    private readonly KnownWords _known;
    private readonly PageReader _reader;
    private readonly Desk _desk;
    private readonly WordEditor _editor;

    public WordEditorTests()
    {
        using var paper = new Paper();
        paper.Write("The meeting with Paul Martin is on Monday", 120, 200);
        _known = new(paper.Words);
        _reader = new(_known, () => "en");
        _editor = new(_reader);
        _desk = new(PageDesk.Scan, new WorkStore(_folder.Root, TimeProvider.System, _ => { }), new(_content, _drawing));
        PngEncoder.Encode(paper.Scan(), 200, _scan);
        for (var i = 0; i < 2; i++) Scan();
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private void Scan() => _desk.Add("Scan", new MemoryStream(_scan.ToArray()), mustBeWhole: true, Cancel);

    private WorkPage Page => _desk.State.Document!.Pages[0];

    [Fact]
    public void Shows_the_words_where_they_are()
    {
        var found = _editor.Read(_desk, Page.Id, Cancel);

        Assert.Equal(["The", "meeting", "with", "Paul", "Martin", "is", "on", "Monday"], found.Words.Select(w => w.Text));
        Assert.All(found.Words, w => Assert.InRange(w.Top + w.Height, 0.45, 0.55));
        Assert.Contains("Arial", found.Fonts);
    }

    [Fact]
    public void Corrects_a_word_and_takes_it_back()
    {
        var before = Page;

        var answer = _editor.Correct(_desk, new(PageDesk.Scan, before.Id, 4, "Martin", "Bernard", null), Cancel);

        Assert.True(answer.Fits);
        Assert.Equal((1, before.Large), (Page.Corrections, Page.Uncorrected));
        Assert.NotEqual(before.Large, Page.Large);
        Assert.Equal(PageEdit.Correct, _desk.State.Document!.Undo);

        _desk.Edit(d => d.Undo());
        Assert.Equal((0, null, before.Large), (Page.Corrections, Page.Uncorrected, Page.Large));
    }

    [Fact]
    public void Writes_with_the_font_that_was_chosen()
    {
        Assert.Equal("Georgia", _editor.Correct(_desk, new(PageDesk.Scan, Page.Id, 4, "Martin", "Bernard", "Georgia"), Cancel).Font);
    }

    [Theory]
    [InlineData(4, "Paul", "Bernard", null, BridgeErrorCodes.PageChanged)]
    [InlineData(99, "Martin", "Bernard", null, BridgeErrorCodes.PageChanged)]
    [InlineData(-1, "Martin", "Bernard", null, BridgeErrorCodes.PageChanged)]
    [InlineData(4, "Martin", "Bernard", "No such font", BridgeErrorCodes.WordNotCorrected)]
    [InlineData(4, "Martin", "a\nb", null, BridgeErrorCodes.WordNotCorrected)]
    public void Refuses_what_it_cannot_correct_and_leaves_the_page(int index, string was, string text, string? font, string code)
    {
        var before = Page;

        var refusal = Assert.Throws<BridgeException>(() => _editor.Correct(_desk, new(PageDesk.Scan, before.Id, index, was, text, font), Cancel));

        Assert.Equal(code, refusal.Code);
        Assert.Equal(before, Page);
    }

    [Fact]
    public void Never_writes_on_a_document_that_came_meanwhile()
    {
        var first = Page.Id;
        _known.Meanwhile = () =>
        {
            _known.Meanwhile = null;
            _desk.Clear();
            Scan();
        };

        Assert.Throws<BridgeException>(() => _editor.Correct(_desk, new(PageDesk.Scan, first, 4, "Martin", "Bernard", null), Cancel));

        Assert.Equal((first, 0), (Page.Id, Page.Corrections));
    }

    [Fact]
    public void Says_that_no_language_can_be_read()
    {
        _known.Installed = null;

        Assert.Equal(BridgeErrorCodes.TextNotRead, Assert.Throws<BridgeException>(() => _editor.Read(_desk, Page.Id, Cancel)).Code);
    }

    [Fact]
    public void Says_that_the_page_is_gone()
    {
        Assert.Equal(BridgeErrorCodes.PagesGone, Assert.Throws<BridgeException>(() => _editor.Read(_desk, 999, Cancel)).Code);
    }

    [Fact]
    public void Reads_each_page_once_and_again_after_a_correction()
    {
        var pages = _desk.State.Document!.Pages;
        foreach (var page in new[] { 0, 1, 0 }) _editor.Read(_desk, pages[page].Id, Cancel);
        Assert.Equal(2, _known.PagesRead);

        _editor.Correct(_desk, new(PageDesk.Scan, pages[0].Id, 4, "Martin", "Bernard", null), Cancel);
        Assert.Equal(2, _known.PagesRead);
        _editor.Read(_desk, pages[0].Id, Cancel);
        Assert.Equal(3, _known.PagesRead);
    }

    public void Dispose()
    {
        _desk.Close(keeps: false);
        _reader.Dispose();
        _drawing.Dispose();
        _folder.Dispose();
    }
}
