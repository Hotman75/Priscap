using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using PrinterApp.Documents.Drawing;

namespace PrinterApp.Documents.Images.Resampling;

/// <summary>Any scale, by quarter turns only: rows then columns, straight from the source to the output.</summary>
/// <remarks>A pixel depends on its own position alone, never on the clip: strips drawn one by one fit together.</remarks>
internal static class StraightResampler
{
    private const int BandLength = 32;

    /// <summary>Held by each thread, 16 bytes each. Only a picture squeezed out of all proportion reaches it.</summary>
    private const int BandPixels = 2_000_000;

    /// <param name="toSource">From the pixels of the output to those of the source.</param>
    public static void Draw(RgbaImage source, PixelOutput output, Affine toSource, PixelSpan columns, PixelSpan lines, CancellationToken cancellation)
    {
        // Turned by a quarter, a row of the source is a column of the output.
        var turned = Math.Abs(toSource.C) > Math.Abs(toSource.A);
        var (alongRow, acrossRows) = turned ? (lines, columns) : (columns, lines);
        var (rowSlope, columnSlope) = turned ? (toSource.C, toSource.B) : (toSource.A, toSource.D);
        alongRow = alongRow.Where(rowSlope, toSource.E, source.Width);
        acrossRows = acrossRows.Where(columnSlope, toSource.F, source.Height);
        if (alongRow.Length == 0 || acrossRows.Length == 0) return;

        var rowWeights = new AxisWeights(alongRow, rowSlope, toSource.E, source.Width);
        var columnWeights = new AxisWeights(acrossRows, columnSlope, toSource.F, source.Height);
        var rowsPerLine = Math.Max(1, Math.Abs(columnSlope));
        var bandLength = (int)Math.Clamp(BandPixels / (rowsPerLine * alongRow.Length), 1, BandLength);
        Parallel.For(0, (acrossRows.Length + bandLength - 1) / bandLength, new ParallelOptions { CancellationToken = cancellation }, i =>
        {
            var start = acrossRows.Start + i * bandLength;
            DrawBand(source, output, rowWeights, columnWeights, alongRow, new(start, Math.Min(start + bandLength, acrossRows.End)), turned);
        });
    }

    private static void DrawBand(
        RgbaImage source, PixelOutput output, AxisWeights rowWeights, AxisWeights columnWeights, PixelSpan alongRow, PixelSpan band, bool turned)
    {
        var rows = columnWeights.Source(band);
        var width = alongRow.Length;
        var resized = ArrayPool<Vector128<float>>.Shared.Rent(checked(rows.Length * width));
        try
        {
            for (var row = rows.Start; row < rows.End; row++)
                ResizeRow(source, row, rowWeights, alongRow, resized.AsSpan((row - rows.Start) * width, width));

            var sums = resized.AsSpan(0, rows.Length * width);
            var line = new Vector128<float>[width];
            var pixels = output.Pixels.Span;
            for (var across = band.Start; across < band.End; across++)
            {
                AddRows(sums, line, columnWeights.First(across) - rows.Start, columnWeights.Of(across));
                for (var i = 0; i < width; i++)
                {
                    var along = alongRow.Start + i;
                    FloatPixel.Store(line[i], pixels.Slice(turned ? output.Offset(across, along) : output.Offset(along, across), output.BytesPerPixel));
                }
            }
        }
        finally
        {
            ArrayPool<Vector128<float>>.Shared.Return(resized);
        }
    }

    private static void ResizeRow(RgbaImage source, int row, AxisWeights weights, PixelSpan output, Span<Vector128<float>> resized)
    {
        ref var pixels = ref FloatPixel.First(source);
        for (var i = 0; i < resized.Length; i++)
        {
            var first = row * source.Width + weights.First(output.Start + i);
            var sum = Vector128<float>.Zero;
            var parts = weights.Of(output.Start + i);
            for (var j = 0; j < parts.Length; j++) sum += FloatPixel.Load(ref pixels, first + j) * parts[j];
            resized[i] = sum;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void AddRows(ReadOnlySpan<Vector128<float>> rows, Span<Vector128<float>> line, int first, ReadOnlySpan<float> weights)
    {
        line.Clear();
        for (var j = 0; j < weights.Length; j++)
        {
            var row = rows.Slice((first + j) * line.Length, line.Length);
            var weight = weights[j];
            for (var i = 0; i < line.Length; i++) line[i] += row[i] * weight;
        }
    }
}
