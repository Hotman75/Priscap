using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;
using PrinterApp.Updates;

namespace PrinterApp.App.Updates;

/// <summary>Where the new versions of this copy come from, and what they replace.</summary>
/// <param name="ProgramFolder">Where the program is.</param>
/// <param name="ProgramName">What its file is called here, when the user may have renamed it.</param>
public sealed record UpdateSetup(UpdateSource Source, string ProgramFolder, string? ProgramName = null)
{
    /// <summary>Only the copy that needs no installation replaces itself. A build without the key of the publisher could check nothing.</summary>
    /// <param name="isFromStore">The Store updates its apps alone.</param>
    public static UpdateSetup For(string programFolder, bool isFromStore, ProductInfo product)
    {
        var replacesItself = product.UpdateKey.Length > 0 && File.Exists(Path.Combine(programFolder, DataFolder.PortableMarker));
        return new(isFromStore ? UpdateSource.Store : replacesItself ? UpdateSource.Releases : UpdateSource.None, programFolder);
    }

    internal static UpdateFeed FeedOf(ProductInfo product) => new(new(product.UpdateUrl), product.UpdateKey, product.FileName);
}
