using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

/// <summary>Commands already run away from the thread of the window: drawing and saving may take their time.</summary>
internal static class PagesCommands
{
    public static void Attach(BridgeDispatcher bridge, WorkService work)
    {
        bridge.Handle(BridgeContract.ReadPages, (desk, _) => Task.FromResult(work.Of(desk.Desk).State));
        bridge.Handle(BridgeContract.TurnPages, (order, _) => Answer.Done(() => work.Turn(order)));
        bridge.Handle(BridgeContract.CropPages, (order, _) => Answer.Done(() => work.Crop(order)));
        bridge.Handle(BridgeContract.DeletePages, (order, _) => Answer.Done(() => work.Delete(order)));
        bridge.Handle(BridgeContract.MovePages, (order, _) => Answer.Done(() => work.Move(order)));
        bridge.Handle(BridgeContract.UndoPages, (desk, _) => Answer.Done(() => work.Undo(desk.Desk)));
        bridge.Handle(BridgeContract.RedoPages, (desk, _) => Answer.Done(() => work.Redo(desk.Desk)));
        bridge.Handle(BridgeContract.ClosePages, (desk, _) => Answer.Done(() => work.Close(desk.Desk)));
        bridge.Handle(BridgeContract.TakeDocument, (document, _) => Task.FromResult(work.Take(document.Id)));
        bridge.Handle(BridgeContract.PagesToPrint, (desk, cancel) => Task.FromResult(work.ToPrint(desk.Desk, cancel)));
        bridge.Handle(BridgeContract.MeasurePages, (order, cancel) => Task.FromResult(work.Measure(order, cancel)));
        bridge.Handle(BridgeContract.ReadTextLanguages, (_, _) => Task.FromResult(work.TextLanguages));
        bridge.Handle(BridgeContract.ReadWords, (page, cancel) => Task.FromResult(work.ReadWords(page, cancel)));
        bridge.Handle(BridgeContract.CorrectWord, (change, cancel) => Task.FromResult(work.Correct(change, cancel)));
        bridge.Handle(BridgeContract.SavePages, (order, cancel) => Task.FromResult(work.Save(order, cancel)));
        bridge.Handle(BridgeContract.ShowSaved, (_, _) => Answer.Done(work.ShowSaved));
        bridge.Handle(BridgeContract.ReadSaveFolder, (_, _) => Task.FromResult(work.Folder));
        bridge.Handle(BridgeContract.ChooseSaveFolder, (_, cancel) => work.ChooseFolderAsync(cancel));
        bridge.Handle(BridgeContract.ReadUnfinished, (_, _) => Task.FromResult(work.Unfinished()));
        bridge.Handle(BridgeContract.ResumeUnfinished, (scan, _) => Answer.Done(() => work.Resume(scan.Id)));
        bridge.Handle(BridgeContract.DiscardUnfinished, (scan, _) => Answer.Done(() => work.Discard(scan.Id)));
        work.Changed += state => bridge.Publish(BridgeContract.PagesChanged, state);
    }
}
