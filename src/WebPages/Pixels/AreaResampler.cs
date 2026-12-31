using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Pixels;

/// <summary>Resizes by averaging all that each new pixel covers: thin lines then fade, and never vanish.</summary>
internal static class AreaResampler
{
    public static PixelImage Resize(PixelImage picture, int width, int height, CancellationToken cancellation = default)
    {
        var parts = picture.BytesPerPixel;
        var result = PixelImage.Create(width, height, picture.Format);
        Resize(picture.Width, picture.Height, parts, width, height,
            (y, line) =>
            {
                cancellation.ThrowIfCancellationRequested();
                var from = picture.Line(y);
                for (var i = 0; i < line.Length; i++) line[i] = from[i];
            },
            (y, line) =>
            {
                var to = result.Line(y);
                for (var i = 0; i < line.Length; i++) to[i] = (byte)Math.Clamp(line[i] + 0.5f, 0, 255);
            });
        return result;
    }

    public static float[] Resize(ReadOnlyMemory<float> values, int fromWidth, int fromHeight, int width, int height)
    {
        var result = new float[width * height];
        Resize(fromWidth, fromHeight, 1, width, height,
            (y, line) => values.Span.Slice(y * fromWidth, fromWidth).CopyTo(line),
            (y, line) => line.CopyTo(result, y * width));
        return result;
    }

    private static void Resize(int fromWidth, int fromHeight, int parts, int width, int height, Action<int, float[]> read, Action<int, float[]> write)
    {
        var (source, narrow, sum) = (new float[fromWidth * parts], new float[width * parts], new float[width * parts]);
        var (across, down) = (Shares(fromWidth, width), Shares(fromHeight, height));
        var current = -1;
        for (var y = 0; y < height; y++)
        {
            Array.Clear(sum);
            for (var i = 0; i < down[y].Weights.Length; i++)
            {
                if (down[y].First + i != current)
                {
                    current = down[y].First + i;
                    read(current, source);
                    Narrow(source, across, parts, narrow);
                }
                var weight = down[y].Weights[i];
                for (var x = 0; x < sum.Length; x++) sum[x] += weight * narrow[x];
            }
            write(y, sum);
        }
    }

    private static void Narrow(float[] from, (int First, float[] Weights)[] across, int parts, float[] to)
    {
        for (var x = 0; x < across.Length; x++)
        {
            var (first, weights) = across[x];
            for (var part = 0; part < parts; part++)
            {
                var sum = 0f;
                for (var i = 0; i < weights.Length; i++) sum += weights[i] * from[(first + i) * parts + part];
                to[x * parts + part] = sum;
            }
        }
    }

    private static (int First, float[] Weights)[] Shares(int from, int to)
    {
        var shares = new (int, float[])[to];
        var size = (double)from / to;
        for (var i = 0; i < to; i++)
        {
            var (start, end) = (i * size, (i + 1) * size);
            var first = Math.Min(from - 1, (int)start);
            var last = Math.Max(first, Math.Min(from, (int)Math.Ceiling(end - 1e-9)) - 1);
            var weights = new float[last - first + 1];
            for (var j = 0; j < weights.Length; j++) weights[j] = (float)((Math.Min(end, first + j + 1) - Math.Max(start, first + j)) / size);
            shares[i] = (first, weights);
        }
        return shares;
    }
}
