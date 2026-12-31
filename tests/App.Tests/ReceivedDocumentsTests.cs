using PrinterApp.App.Documents;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

/// <summary>An update must not close the app while it holds what only the phone could send again.</summary>
public sealed class ReceivedDocumentsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly StepClock _clock = new();
    private readonly NextPicker _picker = new();
    private readonly DocumentsService _documents;

    public ReceivedDocumentsTests() =>
        _documents = new(_picker, new PhoneTest.FakeConverter(), Path.Combine(_folder.Root, "opened"), _ => { }, _clock);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _documents.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task A_file_of_the_phone_is_held_until_it_is_closed()
    {
        Assert.False(_documents.HoldsReceived);
        var token = _documents.Offer(Save("One.pdf", PageDocuments.MixedSizes()));
        Assert.True(_documents.HoldsReceived);
        var opened = (await _documents.OpenDroppedAsync(token, Cancel)).Document!;
        _clock.Pass(TimeSpan.FromDays(1));
        Assert.True(_documents.HoldsReceived);
        _documents.Close(opened.Id);
        Assert.False(_documents.HoldsReceived);
    }

    [Fact]
    public async Task What_is_joined_with_a_file_of_the_phone_is_held_too()
    {
        var one = (await _documents.OpenDroppedAsync(_documents.Offer(Save("One.pdf", PageDocuments.MixedSizes())), Cancel)).Document!;
        _picker.Next = Save("Two.pdf", PageDocuments.MixedSizes());
        var two = (await _documents.ChooseAsync(Cancel)).Document!;
        var both = _documents.Join([one.Id, two.Id], Cancel);
        _documents.Close(one.Id);
        Assert.True(_documents.HoldsReceived);
        _documents.Close(both.Id);
        Assert.False(_documents.HoldsReceived);
    }

    [Fact]
    public async Task A_document_of_the_computer_holds_nothing()
    {
        _picker.Next = Save("One.pdf", PageDocuments.MixedSizes());
        await _documents.ChooseAsync(Cancel);
        Assert.False(_documents.HoldsReceived);
    }

    [Fact]
    public async Task A_file_that_cannot_be_opened_holds_nothing()
    {
        var token = _documents.Offer(Save("Bad.pdf", [1, 2, 3]));
        await Assert.ThrowsAsync<BridgeException>(() => _documents.OpenDroppedAsync(token, Cancel));
        Assert.False(_documents.HoldsReceived);
    }

    [Fact]
    public async Task There_is_time_to_type_a_password_but_nothing_waits_for_it_forever()
    {
        var token = _documents.Offer(Save("Locked.pdf", TextDocuments.EmbeddedFont("secret")));
        var locked = await _documents.OpenDroppedAsync(token, Cancel);
        Assert.Equal(DocumentChoiceStatus.Locked, locked.Status);
        await Assert.ThrowsAsync<BridgeException>(() => _documents.UnlockAsync(locked.LockedId!, "wrong", Cancel));
        Assert.True(_documents.HoldsReceived);
        _clock.Pass(ReceivedDocuments.Patience / 2);
        await Assert.ThrowsAsync<BridgeException>(() => _documents.UnlockAsync(locked.LockedId!, "wrong", Cancel));
        _clock.Pass(ReceivedDocuments.Patience / 2);
        Assert.True(_documents.HoldsReceived);
        _clock.Pass(ReceivedDocuments.Patience);
        Assert.False(_documents.HoldsReceived);

        await _documents.UnlockAsync(locked.LockedId!, "secret", Cancel);
        Assert.True(_documents.HoldsReceived);
    }

    [Fact]
    public async Task An_interface_that_starts_again_frees_everything()
    {
        await _documents.OpenDroppedAsync(_documents.Offer(Save("One.pdf", PageDocuments.MixedSizes())), Cancel);
        _documents.Offer(Save("Two.pdf", PageDocuments.MixedSizes()));
        _documents.CloseAll();
        Assert.False(_documents.HoldsReceived);
    }

    private string Save(string name, byte[] content)
    {
        var path = Path.Combine(_folder.Root, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private sealed class NextPicker : IFilePicker
    {
        public string? Next { get; set; }

        public bool IsAsking => false;

        public Task<string?> PickAsync(CancellationToken cancellationToken) => Task.FromResult(Next);
    }

    private sealed class StepClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Pass(TimeSpan time) => _ticks += time.Ticks;
    }
}
