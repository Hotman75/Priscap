using System.Text;
using PrinterApp.Devices.Hp;

namespace PrinterApp.Devices.Writing;

/// <summary>
/// One change that may be sent to a printer. The list is closed: only the forms made here exist, each one was
/// recorded on a real printer, and each one holds the single value to change, never a whole page of settings.
/// </summary>
internal sealed class PrinterWrite
{
    /// <summary>For the journal: nothing in it tells which printer it is.</summary>
    public string Name { get; }

    /// <summary>Of the cartridge it is about, in the form #RRGGBB.</summary>
    public IReadOnlyList<string> Colors { get; }

    public string Path { get; }

    public ReadOnlyMemory<byte> Body { get; }

    /// <summary>The printer itself offers this change, on the page that was just read.</summary>
    public Func<ReadOnlyMemory<byte>, bool> IsOffered { get; }

    /// <summary>The page can be read and speaks of what is changed: without that, a change that is no longer offered proves nothing.</summary>
    public Func<ReadOnlyMemory<byte>, bool> IsAbout { get; }

    /// <summary>Everything the change does not concern is the same on the two pages.</summary>
    public Func<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>, bool> LeavesTheRest { get; }

    private PrinterWrite(
        string name, IReadOnlyList<string> colors, string path, string body, Func<ReadOnlyMemory<byte>, bool> isOffered,
        Func<ReadOnlyMemory<byte>, bool> isAbout, Func<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>, bool> leavesTheRest) =>
        (Name, Colors, Path, Body, IsOffered, IsAbout, LeavesTheRest) = (name, colors, path, Encoding.UTF8.GetBytes(body), isOffered, isAbout, leavesTheRest);

    /// <summary>Tells an HP printer to go on with a cartridge that is almost empty, as "Continue" does on its screen.</summary>
    /// <param name="label">The colors of the cartridge, as the printer writes them: "CMY", "K".</param>
    /// <exception cref="ArgumentException">This is not the label of a cartridge.</exception>
    public static PrinterWrite ContinueWithCartridge(string label)
    {
        if (!HpCartridgesPage.IsLabel(label)) throw new ArgumentException("Not the label of a cartridge.", nameof(label));
        return new($"continue with the cartridge {label}", HpCartridgesPage.ColorsOf(label), HpCartridgesPage.Path, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <ConsumableConfigDyn xmlns="http://www.hp.com/schemas/imaging/con/ledm/consumableconfigdyn/2007/11/19" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:schemaLocation="http://www.hp.com/schemas/imaging/con/ledm/consumableconfigdyn/2007/11/19 ConsumableConfigDyn.xsd">
            	<ConsumableInfo>
            		<ConsumableLabelCode xmlns="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/">{label}</ConsumableLabelCode>
            		<ConsumableStateAvailableActions xmlns="http://www.hp.com/schemas/imaging/con/dictionaries/1.0/">
            			<ConsumableState>veryLow</ConsumableState>
            			<SelectedAction>continue</SelectedAction>
            		</ConsumableStateAvailableActions>
            	</ConsumableInfo>
            </ConsumableConfigDyn>

            """.ReplaceLineEndings("\n"),
            page => HpCartridgesPage.Waiting(page).Contains(label),
            page => HpCartridgesPage.Has(page, label),
            (before, after) => HpCartridgesPage.IsSameApartFrom(label, before, after));
    }
}
