namespace PrinterApp.Export;

/// <param name="Resolution">In pixels per inch, at most.</param>
/// <param name="Quality">Of the JPEG, from 1 to 100.</param>
internal readonly record struct PictureQuality(int Resolution, int Quality)
{
    /// <summary>For a page that has to be drawn, when nothing has to be saved.</summary>
    public static readonly PictureQuality Finest = new(int.MaxValue, 92);

    /// <summary>From the best to the worst that can still be read.</summary>
    public static readonly IReadOnlyList<PictureQuality> Steps =
        [new(300, 85), new(200, 80), new(150, 75), new(150, 60), new(120, 55), new(100, 45), new(75, 35)];

    public bool IsBetterThan(PictureQuality other) =>
        Resolution > other.Resolution || (Resolution == other.Resolution && Quality > other.Quality);

    /// <returns>Null to leave the pages as they are.</returns>
    public static PictureQuality? Of(PdfQuality quality) => quality switch
    {
        PdfQuality.Original => null,
        PdfQuality.Standard => new(200, 80),
        PdfQuality.Small => new(150, 60),
        _ => throw new ArgumentOutOfRangeException(nameof(quality), quality, "Unknown quality."),
    };
}
