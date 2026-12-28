using System.Numerics;

namespace PrinterApp.Documents.Drawing;

/// <summary>x' = A x + C y + E, y' = B x + D y + F. In double: a pixel far from the origin must not drift.</summary>
internal readonly record struct Affine(double A, double B, double C, double D, double E, double F)
{
    public static Affine Scale(double x, double y) => new(x, 0, 0, y, 0, 0);

    public static Affine From(Matrix3x2 m) => new(m.M11, m.M12, m.M21, m.M22, m.M31, m.M32);

    public (double X, double Y) Apply(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

    public Affine Then(Affine next)
    {
        var (e, f) = next.Apply(E, F);
        return new(
            next.A * A + next.C * B, next.B * A + next.D * B,
            next.A * C + next.C * D, next.B * C + next.D * D,
            e, f);
    }

    /// <summary>Null when everything is flattened on a line or a point: there is nothing to see.</summary>
    public Affine? Invert()
    {
        var determinant = A * D - B * C;
        if (determinant == 0 || !double.IsFinite(1 / determinant)) return null;
        return new(
            D / determinant, -B / determinant, -C / determinant, A / determinant,
            (C * F - D * E) / determinant, (B * E - A * F) / determinant);
    }
}
