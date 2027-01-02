using System.Collections.Concurrent;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.Bridge.Tests;

public sealed class BridgeDispatcherTests : IDisposable
{
    private readonly FakeTransport _transport = new();
    private readonly ConcurrentQueue<Exception> _reported = new();
    private readonly BridgeDispatcher _bridge;
    private Func<Nothing, CancellationToken, Task<AppInfo>> _info =
        (_, _) => Task.FromResult(new AppInfo("App", "1.0", "https://repo.example", "/content/1"));

    public BridgeDispatcherTests()
    {
        _bridge = new BridgeDispatcher(_transport, _reported.Enqueue);
        _bridge.Handle(BridgeContract.ReportFailure, (_, _) => Task.FromResult(new Nothing()));
        _bridge.Handle(BridgeContract.AppInfo, (request, cancel) => _info(request, cancel));
        _bridge.Handle(BridgeContract.ReadSettings, (_, _) => Task.FromResult(AppSettings.Default));
        _bridge.Handle(BridgeContract.SaveSettings, (settings, _) => Task.FromResult(settings));
        Ignore(BridgeContract.ReadPrinters);
        Ignore(BridgeContract.SelectPrinter);
        Ignore(BridgeContract.RefreshPrinter);
        Ignore(BridgeContract.ContinuePrinter);
        Ignore(BridgeContract.ExaminePrinter);
        Ignore(BridgeContract.IdentifyPrinter);
        Ignore(BridgeContract.RenamePrinter);
        Ignore(BridgeContract.RemovePrinter);
        Ignore(BridgeContract.ReadPrinterSettings);
        Ignore(BridgeContract.SetPrinterSleep);
        Ignore(BridgeContract.SetPrinterKeySound);
        Ignore(BridgeContract.SetPrinterScreenLanguage);
        Ignore(BridgeContract.ReadInkUse);
        Ignore(BridgeContract.ReadInkOfPrints);
        Ignore(BridgeContract.ReadSent);
        Ignore(BridgeContract.MarkPauseRead);
        Ignore(BridgeContract.RemindOfPauses);
        Ignore(BridgeContract.ReadSupplyReferences);
        Ignore(BridgeContract.ReadBuyingGuide);
        Ignore(BridgeContract.ReadRefills);
        Ignore(BridgeContract.ReadEndingRefills);
        Ignore(BridgeContract.NoteRefill);
        Ignore(BridgeContract.ReadUpkeep);
        Ignore(BridgeContract.BeginCleaning);
        Ignore(BridgeContract.EndCleaning);
        Ignore(BridgeContract.AbandonCleaning);
        Ignore(BridgeContract.RemindOfUpkeep);
        Ignore(BridgeContract.PrintTestPage);
        Ignore(BridgeContract.NoteReferences);
        Ignore(BridgeContract.OpenMakerSite);
        Ignore(BridgeContract.ReadPageCosts);
        Ignore(BridgeContract.SetCartridgePrice);
        Ignore(BridgeContract.ReadCartridgeLog);
        Ignore(BridgeContract.SetStayPrice);
        Ignore(BridgeContract.ReadCostComparison);
        Ignore(BridgeContract.SetCostOffers);
        Ignore(BridgeContract.CheckTrouble);
        Ignore(BridgeContract.RepairTrouble);
        Ignore(BridgeContract.UndoRepair);
        Ignore(BridgeContract.ReportTrouble);
        Ignore(BridgeContract.AddFoundPrinter);
        Ignore(BridgeContract.AddPrinterAt);
        Ignore(BridgeContract.StartSearch);
        Ignore(BridgeContract.StopSearch);
        Ignore(BridgeContract.ReadSearch);
        Ignore(BridgeContract.ChooseDocument);
        Ignore(BridgeContract.OpenDropped);
        Ignore(BridgeContract.UnlockDocument);
        Ignore(BridgeContract.JoinDocuments);
        Ignore(BridgeContract.CloseDocument);
        Ignore(BridgeContract.ReadPrintOffer);
        Ignore(BridgeContract.PreviewPrint);
        Ignore(BridgeContract.ReadInkGain);
        Ignore(BridgeContract.StartPrint);
        Ignore(BridgeContract.CancelPrint);
        Ignore(BridgeContract.ReadPrint);
        Ignore(BridgeContract.DismissPrint);
        Ignore(BridgeContract.ReadScanOffer);
        Ignore(BridgeContract.ReadFeeder);
        Ignore(BridgeContract.StartScan);
        Ignore(BridgeContract.StopScan);
        Ignore(BridgeContract.ReadScan);
        Ignore(BridgeContract.DismissScan);
        Ignore(BridgeContract.ReadPages);
        Ignore(BridgeContract.TurnPages);
        Ignore(BridgeContract.CropPages);
        Ignore(BridgeContract.DeletePages);
        Ignore(BridgeContract.MovePages);
        Ignore(BridgeContract.UndoPages);
        Ignore(BridgeContract.RedoPages);
        Ignore(BridgeContract.ClosePages);
        Ignore(BridgeContract.TakeDocument);
        Ignore(BridgeContract.PagesToPrint);
        Ignore(BridgeContract.MeasurePages);
        Ignore(BridgeContract.ReadTextLanguages);
        Ignore(BridgeContract.ReadWords);
        Ignore(BridgeContract.CorrectWord);
        Ignore(BridgeContract.SavePages);
        Ignore(BridgeContract.ShowSaved);
        Ignore(BridgeContract.ReadSaveFolder);
        Ignore(BridgeContract.ChooseSaveFolder);
        Ignore(BridgeContract.ReadUnfinished);
        Ignore(BridgeContract.ResumeUnfinished);
        Ignore(BridgeContract.DiscardUnfinished);
        Ignore(BridgeContract.ReadUpdates);
        Ignore(BridgeContract.CheckUpdates);
        Ignore(BridgeContract.PostponeUpdate);
        Ignore(BridgeContract.InstallUpdate);
        Ignore(BridgeContract.CancelUpdate);
        Ignore(BridgeContract.DismissUpdateResult);
        Ignore(BridgeContract.OpenDevicePage);
        Ignore(BridgeContract.PlaceDevicePage);
        Ignore(BridgeContract.TrustDevicePage);
        Ignore(BridgeContract.CloseDevicePage);
        Ignore(BridgeContract.OpenPhone);
        Ignore(BridgeContract.ClosePhone);
        Ignore(BridgeContract.RemoveReceived);
        Ignore(BridgeContract.TakeReceived);
        Ignore(BridgeContract.OpenNetworkSettings);
        _bridge.Start();
    }

    /// <summary>Not used by these tests, but the bridge wants every command.</summary>
    private void Ignore<TRequest, TResponse>(Command<TRequest, TResponse> command) where TRequest : notnull where TResponse : notnull =>
        _bridge.Handle(command, (_, _) => throw new NotSupportedException());

    public void Dispose() => _bridge.Dispose();

    [Fact]
    public async Task A_command_gets_its_answer()
    {
        _transport.Receive("""{"kind":"request","id":7,"name":"settings.save","data":{"theme":"dark","language":"french","inkSaving":"balanced","updateChecks":"daily"}}""");
        var answer = await _transport.NextAsync();
        Assert.Equal("response", answer.GetProperty("kind").GetString());
        Assert.Equal(7, answer.GetProperty("id").GetInt32());
        Assert.True(answer.GetProperty("ok").GetBoolean());
        Assert.Equal("dark", answer.GetProperty("data").GetProperty("theme").GetString());
        Assert.Equal("french", answer.GetProperty("data").GetProperty("language").GetString());
    }

    [Theory]
    [InlineData("""{"kind":"request","id":1,"name":"nope","data":{}}""", BridgeErrorCodes.UnknownCommand)]
    [InlineData("""{"kind":"request","id":1,"name":"settings.save","data":{"theme":"dark"}}""", BridgeErrorCodes.InvalidRequest)]
    [InlineData("""{"kind":"request","id":1,"name":"settings.save","data":{"theme":"pink","language":"french","inkSaving":"none"}}""", BridgeErrorCodes.InvalidRequest)]
    [InlineData("""{"kind":"request","id":1,"name":"settings.save"}""", BridgeErrorCodes.InvalidRequest)]
    public async Task A_wrong_request_is_refused(string json, string code)
    {
        _transport.Receive(json);
        Assert.Equal(code, await NextErrorAsync());
    }

    [Fact]
    public async Task An_unexpected_failure_is_reported_without_leaking_its_details()
    {
        _info = (_, _) => throw new InvalidOperationException(@"C:\private\path");
        _transport.Receive("""{"kind":"request","id":1,"name":"app.info","data":{}}""");
        var answer = await _transport.NextAsync();
        Assert.Equal(BridgeErrorCodes.Unexpected, answer.GetProperty("error").GetProperty("code").GetString());
        Assert.DoesNotContain("private", answer.GetRawText(), StringComparison.Ordinal);
        Assert.Single(_reported);
    }

    [Fact]
    public async Task A_running_command_can_be_cancelled()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _info = async (_, cancel) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, cancel);
            throw new InvalidOperationException("Never reached.");
        };
        _transport.Receive("""{"kind":"request","id":3,"name":"app.info","data":{}}""");
        await started.Task;
        _transport.Receive("""{"kind":"cancel","id":3}""");
        Assert.Equal(BridgeErrorCodes.Canceled, await NextErrorAsync());
        Assert.Empty(_reported);
    }

    [Fact]
    public async Task A_new_interface_abandons_the_commands_of_the_previous_one()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _info = async (_, cancel) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, cancel);
            throw new InvalidOperationException("Never reached.");
        };
        _transport.Receive("""{"kind":"request","id":3,"name":"app.info","data":{}}""");
        await started.Task;
        _bridge.CancelAll();
        Assert.Equal(BridgeErrorCodes.Canceled, await NextErrorAsync());
    }

    [Fact]
    public async Task Closing_waits_for_what_is_being_written()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var written = false;
        _info = async (_, _) =>
        {
            started.SetResult();
            await Task.Delay(200, CancellationToken.None);
            written = true;
            return new AppInfo("App", "1.0", "https://repo.example", "/content/1");
        };
        _transport.Receive("""{"kind":"request","id":4,"name":"app.info","data":{}}""");
        await started.Task;
        _bridge.Dispose();
        Assert.True(written);
    }

    [Fact]
    public async Task An_event_reaches_the_interface()
    {
        _bridge.Publish(BridgeContract.SettingsChanged, AppSettings.Default);
        var message = await _transport.NextAsync();
        Assert.Equal("event", message.GetProperty("kind").GetString());
        Assert.Equal("settings.changed", message.GetProperty("name").GetString());
        Assert.Equal("system", message.GetProperty("data").GetProperty("theme").GetString());
    }

    [Fact]
    public void Text_that_is_not_a_message_is_reported_and_ignored()
    {
        _transport.Receive("not json");
        Assert.Single(_reported);
        Assert.True(_transport.IsSilent);
    }

    [Fact]
    public void The_bridge_does_not_start_with_a_missing_command()
    {
        using var incomplete = new BridgeDispatcher(new FakeTransport(), _ => { });
        Assert.Throws<InvalidOperationException>(incomplete.Start);
    }

    private async Task<string?> NextErrorAsync()
    {
        var answer = await _transport.NextAsync();
        Assert.False(answer.GetProperty("ok").GetBoolean());
        return answer.GetProperty("error").GetProperty("code").GetString();
    }

    [Fact]
    public void Every_command_is_listed_in_the_contract()
    {
        var declared = typeof(BridgeContract).GetFields().Select(field => field.GetValue(null)).OfType<CommandDescriptor>();
        Assert.Empty(declared.Except(BridgeContract.Commands));
    }
}
