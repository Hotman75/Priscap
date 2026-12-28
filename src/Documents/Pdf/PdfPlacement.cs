using PrinterApp.Documents.Drawing;

namespace PrinterApp.Documents.Pdf;

/// <summary>
/// Where a page goes, as the interruptible drawing of PDFium wants it: whole pixels and quarter turns. The edges
/// move by half a pixel at most, onto the pixels whose center the page covers.
/// </summary>
/// <param name="Turns">Quarter turns, clockwise.</param>
internal readonly record struct PdfPlacement(int Left, int Top, int Width, int Height, int Turns)
{
    /// <summary>PDFium multiplies the sides, and must not overflow.</summary>
    private const double Farthest = 1 << 24;

    /// <returns>Null for a page that is slanted, mirrored, or too far or too small for whole pixels.</returns>
    public static PdfPlacement? Of(Affine matrix, double pageWidth, double pageHeight)
    {
        int turns;
        if (matrix is { B: 0, C: 0 } && matrix.A * matrix.D > 0) turns = matrix.A > 0 ? 0 : 2;
        else if (matrix is { A: 0, D: 0 } && matrix.B * matrix.C < 0) turns = matrix.B > 0 ? 1 : 3;
        else return null;

        var (x1, y1) = matrix.Apply(0, 0);
        var (x2, y2) = matrix.Apply(pageWidth, pageHeight);
        double[] edges = [Edge(Math.Min(x1, x2)), Edge(Math.Min(y1, y2)), Edge(Math.Max(x1, x2)), Edge(Math.Max(y1, y2))];
        if (!edges.All(e => Math.Abs(e) < Farthest)) return null;
        var (width, height) = ((int)(edges[2] - edges[0]), (int)(edges[3] - edges[1]));
        return width > 0 && height > 0 ? new((int)edges[0], (int)edges[1], width, height, turns) : null;

        // The first pixel whose center is at or after the edge.
        static double Edge(double position) => Math.Ceiling(position - 0.5);
    }
}
