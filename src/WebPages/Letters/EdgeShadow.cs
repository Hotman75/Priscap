using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>Tells the shadows that a scan shows along the edges of a sheet from what is written near them.</summary>
/// <param name="width">In fine pixels.</param>
/// <param name="height">In fine pixels.</param>
internal sealed class EdgeShadow(int width, int height)
{
    /// <summary>In fine pixels, from the edge.</summary>
    private const int Band = 20, Deepest = 80;

    /// <summary>The part of a shadow that may go out of the band.</summary>
    private const double Outside = 0.05;

    public bool Is(Blobs blobs, Blob blob)
    {
        var (right, bottom) = (blob.X + blob.Width, blob.Y + blob.Height);
        if (blob.X >= Band && blob.Y >= Band && right <= width - Band && bottom <= height - Band) return false;
        // Uneven, it is deeper, but it comes from the very edge.
        if ((blob.X <= 2 || right >= width - 2) && blob.Width <= Deepest && blob.Height > blob.Width) return true;
        if ((blob.Y <= 2 || bottom >= height - 2) && blob.Height <= Deepest && blob.Width > blob.Height) return true;
        var count = 0;
        for (var y = Math.Max(0, Band - blob.Y); y < Math.Min(blob.Height, height - Band - blob.Y); y++)
            for (var x = Math.Max(0, Band - blob.X); x < Math.Min(blob.Width, width - Band - blob.X); x++)
                if (blobs.Has(blob, x, y)) count++;
        return count <= Outside * blob.Count;
    }
}
