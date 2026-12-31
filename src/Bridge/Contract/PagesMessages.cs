namespace PrinterApp.Bridge.Contract;

/// <summary>Where pages are worked on: scans to keep, those of a photocopy, or a document corrected before it is printed.</summary>
public enum PageDesk { Scan, Copy, Print }

public sealed record DeskReference(PageDesk Desk);

/// <summary>In fractions of the whole page, turned as it is shown.</summary>
public sealed record CropFrame(double Left, double Top, double Width, double Height);

/// <summary>What the next undo, or redo, is about.</summary>
public enum PageEdit { Add, Move, Turn, Delete, Crop, Straighten, Tidy, Correct }

/// <param name="Thumbnail">The address of a small picture.</param>
/// <param name="Whole">Straightened and turned, but not cropped: to draw a crop frame on.</param>
/// <param name="Original">As it was scanned, only turned. Null when the page is shown so already.</param>
/// <param name="Width">In points, as shown.</param>
/// <param name="IsStuck">The sheet stopped moving while it was read: the page has to be scanned again.</param>
/// <param name="Suggestion">A frame around what the page holds, to propose when cropping.</param>
/// <param name="Corrections">How many times a word of the page was corrected.</param>
/// <param name="Uncorrected">The page without its corrections. Null when it has none.</param>
public sealed record WorkPage(
    int Id, string Thumbnail, string Large, string Whole, string? Original, double Width, double Height,
    CropFrame? Crop, bool IsStraightened, bool IsBlank, bool IsStuck, CropFrame? Suggestion, int Corrections, string? Uncorrected);

/// <param name="IsSaved">Closing it would lose nothing.</param>
public sealed record WorkDocument(string Id, string Name, IReadOnlyList<WorkPage> Pages, PageEdit? Undo, PageEdit? Redo, bool IsSaved);

public sealed record DeskState(PageDesk Desk, WorkDocument? Document);

/// <param name="Pages">By their identifiers.</param>
public sealed record PageSet(PageDesk Desk, IReadOnlyList<int> Pages);

/// <param name="QuarterTurns">Clockwise; the other way when negative.</param>
public sealed record PageTurn(PageDesk Desk, IReadOnlyList<int> Pages, int QuarterTurns);

/// <param name="Frame">Null to have the whole page again.</param>
public sealed record PageCrop(PageDesk Desk, IReadOnlyList<int> Pages, CropFrame? Frame);

/// <param name="Before">The page they go before. Null for the end.</param>
public sealed record PageMove(PageDesk Desk, IReadOnlyList<int> Pages, int? Before);

/// <summary>A searchable PDF looks like a plain one. Its text can also be searched, selected and copied.
/// The formats for text only hold what was read on the pages. A web page has the text alone; with its layout,
/// it also has the colors, the pictures, the tables and the fields of the paper. A spreadsheet has the text in rows and
/// columns, with the amounts as numbers.</summary>
public enum SaveFormat { Pdf, SearchablePdf, ArchivePdf, Word, OpenDocument, PlainText, Markdown, WebPage, WebLayout, Epub, Slides, Excel, OpenSpreadsheet, Csv, Jpeg, Png, Tiff, Svg }

public enum SaveQuality { Original, Standard, Small }

/// <summary>JPEG and PNG pictures are saved one file per page. The quality and the largest size are only for a PDF.</summary>
/// <param name="Name">Without an extension.</param>
/// <param name="MaximumBytes">The quality then goes down as far as needed to fit.</param>
public sealed record SaveOrder(PageDesk Desk, string Name, SaveFormat Format, SaveQuality Quality, long? MaximumBytes);

/// <param name="Fits">False when the pages cannot be made as light as asked.</param>
public sealed record SaveMeasure(long Bytes, bool Fits);

/// <summary>Language tags, such as "fr" or "fr-FR".</summary>
/// <param name="Wanted">The one of the user.</param>
/// <param name="Used">The one the text is read in: another one when this computer cannot read the one wanted. Null when it reads none.</param>
public sealed record TextLanguages(string Wanted, string? Used);

/// <param name="Name">Of the file, or of the first one.</param>
/// <param name="Folder">Its name only.</param>
/// <param name="LosesPassword">Pages came from a protected file, and this one is not.</param>
public sealed record SavedDocument(string Name, string Folder, int Files, long Bytes, bool Fits, bool LosesPassword);

/// <param name="Name">Of the folder. The interface never sees its path.</param>
public sealed record SaveFolder(string Name);

/// <summary>A scan that was not saved when the app stopped.</summary>
public sealed record UnfinishedScan(string Id, string Name, int PageCount);

public sealed record UnfinishedScans(IReadOnlyList<UnfinishedScan> Scans);

public sealed record UnfinishedReference(string Id);

public sealed record PageReference(PageDesk Desk, int Page);

/// <summary>A word that can be corrected. Its frame is in fractions of the page as shown.</summary>
/// <param name="Index">Its rank among all the words of the page.</param>
public sealed record EditableWord(int Index, string Text, double Left, double Top, double Width, double Height);

/// <param name="Fonts">Those a word can be written with.</param>
public sealed record PageWords(IReadOnlyList<EditableWord> Words, IReadOnlyList<string> Fonts);

/// <param name="Was">The word as it was shown: nothing is changed if the page holds another one there by now.</param>
/// <param name="Text">Empty to take the word away.</param>
/// <param name="Font">Null for the one closest to the page.</param>
public sealed record WordChange(PageDesk Desk, int Page, int Index, string Was, string Text, string? Font);

/// <param name="Fits">False when the line had no room for the word: it now runs over what is next to it.</param>
public sealed record WordChanged(string Font, bool Fits);
