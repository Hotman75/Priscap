namespace PrinterApp.App.Documents;

/// <summary>Reads with the system the pictures that few programs can open.</summary>
public interface IPictureConverter
{
    /// <summary>Writes a photo again as a JPEG, upright.</summary>
    /// <returns>False when this computer cannot read it.</returns>
    /// <exception cref="PrinterApp.Documents.DocumentException">It is too large.</exception>
    bool TryConvert(string photo, string jpeg);

    /// <summary>Writes each page of a TIFF as a PNG, upright and of the same size on paper.</summary>
    /// <param name="newPage">Gives the place of the next page. It stays open.</param>
    /// <returns>False when this computer cannot read it: the pages already written are worth nothing.</returns>
    /// <exception cref="PrinterApp.Documents.DocumentException">It is too large.</exception>
    bool TrySplit(string tiff, Func<Stream> newPage, CancellationToken cancellationToken);
}
