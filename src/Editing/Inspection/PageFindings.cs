using PrinterApp.Editing.Pages;

namespace PrinterApp.Editing.Inspection;

/// <summary>What a page looks like, as it is shown. Each finding is left out when in doubt: a page is better kept as it came than spoilt.</summary>
/// <param name="Slant">What to straighten the page by, in degrees, clockwise. 0 when it is straight, or when nothing tells.</param>
/// <param name="Content">What holds all that can be seen on the page once straightened, with a margin. Null when that is the whole page, or nothing.</param>
/// <param name="IsPicture">The content is one solid block, such as a photo laid on the glass: the rest is the lid of the scanner.</param>
/// <param name="IsBlank">Nothing but paper, and maybe dust.</param>
/// <param name="IsStuck">The sheet stopped moving while it was read: the rest of the page is missing.</param>
public sealed record PageFindings(double Slant, CropBox? Content, bool IsPicture, bool IsBlank, bool IsStuck = false)
{
    public static PageFindings None { get; } = new(0, null, false, false);
}
