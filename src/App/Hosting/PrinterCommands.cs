using PrinterApp.App.Buying;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

/// <summary>Links what the interface asks about printers to the service that does it.</summary>
internal static class PrinterCommands
{
    public static void Attach(BridgeDispatcher bridge, PrintersService printers, MakerSiteOpener sites)
    {
        bridge.Handle(BridgeContract.ReadPrinters, (_, _) => Task.FromResult(printers.Current));
        bridge.Handle(BridgeContract.SelectPrinter, (printer, _) => Done(() => printers.Select(printer.Id)));
        bridge.Handle(BridgeContract.RefreshPrinter, (printer, cancel) => Done(printers.RefreshAsync(printer.Id, cancel)));
        bridge.Handle(BridgeContract.ExaminePrinter, (printer, cancel) => Done(printers.ExamineAsync(printer.Id, cancel)));
        bridge.Handle(BridgeContract.IdentifyPrinter, (printer, cancel) => Done(printers.IdentifyAsync(printer.Id, cancel)));
        bridge.Handle(BridgeContract.ContinuePrinter, (printer, cancel) => Done(printers.ContinueAsync(printer.Id, cancel)));
        bridge.Handle(BridgeContract.ReadSent, (printer, _) => Task.FromResult(printers.ReadSent(printer.Id)));
        bridge.Handle(BridgeContract.RenamePrinter, (change, _) => Done(() => printers.Rename(change.Id, change.Name)));
        bridge.Handle(BridgeContract.RemovePrinter, (printer, _) => Done(() => printers.Remove(printer.Id)));
        bridge.Handle(BridgeContract.ReadPrinterSettings, (printer, cancel) => printers.ReadSettingsAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.SetPrinterSleep, (choice, cancel) => printers.SetSleepAsync(choice.Id, choice.Minutes, cancel));
        bridge.Handle(BridgeContract.SetPrinterKeySound, (choice, cancel) => printers.SetKeySoundAsync(choice.Id, choice.Level, cancel));
        bridge.Handle(BridgeContract.SetPrinterScreenLanguage, (choice, cancel) => printers.SetScreenLanguageAsync(choice.Id, choice.Language, cancel));
        bridge.Handle(BridgeContract.ReadInkUse, (printer, cancel) => printers.ReadInkUseAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.ReadInkOfPrints, (printer, _) => Task.FromResult(printers.ReadInkOfPrints(printer.Id)));
        bridge.Handle(BridgeContract.MarkPauseRead, (printer, _) => Done(() => printers.MarkPauseRead(printer.Id)));
        bridge.Handle(BridgeContract.RemindOfPauses, (reminder, _) => Done(() => printers.RemindOfPauses(reminder.Id, reminder.Days)));
        bridge.Handle(BridgeContract.ReadSupplyReferences, (printer, token) => printers.ReadSupplyReferencesAsync(printer.Id, token));
        bridge.Handle(BridgeContract.ReadBuyingGuide, (printer, token) => printers.ReadBuyingGuideAsync(printer.Id, token));
        bridge.Handle(BridgeContract.ReadRefills, (printer, token) => printers.ReadRefillsAsync(printer.Id, token));
        bridge.Handle(BridgeContract.ReadEndingRefills, (printer, token) => printers.ReadEndingRefillsAsync(printer.Id, token));
        bridge.Handle(BridgeContract.NoteRefill, printers.NoteRefillAsync);
        bridge.Handle(BridgeContract.NoteReferences, (noted, _) => Task.FromResult(printers.NoteReferences(noted.Id, noted.References)));
        bridge.Handle(BridgeContract.OpenMakerSite, (printer, token) => sites.OpenAsync(printers.ModelOf(printer.Id), token));
        bridge.Handle(BridgeContract.ReadPageCosts, (printer, _) => Task.FromResult(printers.ReadPageCosts(printer.Id)));
        bridge.Handle(BridgeContract.SetCartridgePrice, (pricing, _) => Task.FromResult(printers.SetCartridgePrice(pricing.Id, pricing.Cartridge, pricing.Amount)));
        bridge.Handle(BridgeContract.ReadCartridgeLog, (printer, _) => Task.FromResult(printers.ReadCartridgeLog(printer.Id)));
        bridge.Handle(BridgeContract.SetStayPrice, (pricing, _) => Task.FromResult(printers.SetStayPrice(pricing.Id, pricing.Cartridge, pricing.Since, pricing.Amount)));
        bridge.Handle(BridgeContract.ReadCostComparison, (printer, _) => Task.FromResult(printers.ReadCostComparison(printer.Id)));
        bridge.Handle(BridgeContract.SetCostOffers, (typed, _) => Task.FromResult(printers.SetCostOffers(typed.Id, typed.Offers)));
        bridge.Handle(BridgeContract.AddFoundPrinter, async (found, cancel) => new PrinterReference(await printers.AddFoundAsync(found.Id, cancel)));
        bridge.Handle(BridgeContract.AddPrinterAt, async (typed, cancel) => new PrinterReference(await printers.AddAtAsync(typed.Address, cancel)));
        bridge.Handle(BridgeContract.StartSearch, (request, _) => Done(() => printers.Search.Start(request.IsWide)));
        bridge.Handle(BridgeContract.StopSearch, (_, _) => Done(printers.Search.Stop));
        bridge.Handle(BridgeContract.ReadSearch, (_, _) => Task.FromResult(printers.Search.Progress));

        printers.Changed += list => bridge.Publish(BridgeContract.PrintersChanged, list);
        printers.PageCostsChanged += id => bridge.Publish(BridgeContract.PageCostsChanged, new(id.ToString()));
        printers.FoundAgain += id => bridge.Publish(BridgeContract.PrinterFoundAgain, new(id.ToString()));
        printers.Search.Changed += progress => bridge.Publish(BridgeContract.SearchChanged, progress);
    }

    private static Task<Nothing> Done(Action work)
    {
        work();
        return Task.FromResult(new Nothing());
    }

    private static async Task<Nothing> Done(Task work)
    {
        await work;
        return new();
    }
}
