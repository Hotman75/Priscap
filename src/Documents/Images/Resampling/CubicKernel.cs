namespace PrinterApp.Documents.Images.Resampling;

/// <summary>Catmull-Rom: sharp, and almost without the halos that wider filters leave around lines.</summary>
internal static class CubicKernel
{
    /// <summary>The weight is zero from this distance on.</summary>
    public const int Radius = 2;

    public static double Weight(double distance)
    {
        var x = Math.Abs(distance);
        if (x < 1) return (1.5 * x - 2.5) * x * x + 1;
        return x < Radius ? ((-0.5 * x + 2.5) * x - 4) * x + 2 : 0;
    }
}
