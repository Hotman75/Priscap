using System.Runtime.Intrinsics;
using PrinterApp.Documents.Drawing;

namespace PrinterApp.Documents.Images.Resampling;

/// <summary>Any angle: the image is first shrunk upright to its final scale, then read between its pixels.</summary>
internal static class SlantedResampler
{
    private const int Taps = CubicKernel.Radius * 2;

    public static void Draw(RgbaImage source, PixelOutput output, Affine toSource, PageArea area, CancellationToken cancellation)
    {
        if (toSource.Invert() is not { } toOutput) return;
        // Whole image, whatever the clip: strips drawn one by one must fit together.
        var width = Shrunk(source.Width, Math.Sqrt(toOutput.A * toOutput.A + toOutput.B * toOutput.B));
        var height = Shrunk(source.Height, Math.Sqrt(toOutput.C * toOutput.C + toOutput.D * toOutput.D));
        var image = source;
        if (width < source.Width || height < source.Height)
        {
            image = new(width, height, new byte[checked(width * height * RgbaImage.BytesPerPixel)]);
            var scale = Affine.Scale((double)source.Width / width, (double)source.Height / height);
            StraightResampler.Draw(source, PixelOutput.To(image), scale, new(0, width), new(0, height), cancellation);
            toSource = toSource.Then(Affine.Scale((double)width / source.Width, (double)height / source.Height));
        }
        Parallel.For(area.Lines.Start, area.Lines.End, new ParallelOptions { CancellationToken = cancellation }, y => DrawLine(image, output, toSource, area.On(y), y));
    }

    private static int Shrunk(int length, double scale) => (int)Math.Clamp(Math.Ceiling(length * scale), 1, length);

    private static void DrawLine(RgbaImage image, PixelOutput output, Affine toImage, PixelSpan span, int y)
    {
        var pixels = output.Pixels.Span;
        for (var x = span.Start; x < span.End; x++)
        {
            var (u, v) = toImage.Apply(x + 0.5, y + 0.5);
            FloatPixel.Store(Read(image, u - 0.5, v - 0.5), pixels.Slice(output.Offset(x, y), output.BytesPerPixel));
        }
    }

    private static Vector128<float> Read(RgbaImage image, double u, double v)
    {
        ref var pixels = ref FloatPixel.First(image);
        var (left, top) = ((int)Math.Floor(u), (int)Math.Floor(v));
        Span<float> across = stackalloc float[Taps];
        for (var i = 0; i < Taps; i++) across[i] = (float)CubicKernel.Weight(left + i - 1 - u);
        var sum = Vector128<float>.Zero;
        for (var j = 0; j < Taps; j++)
        {
            var row = Math.Clamp(top + j - 1, 0, image.Height - 1) * image.Width;
            var line = Vector128<float>.Zero;
            for (var i = 0; i < Taps; i++) line += FloatPixel.Load(ref pixels, row + Math.Clamp(left + i - 1, 0, image.Width - 1)) * across[i];
            sum += line * (float)CubicKernel.Weight(top + j - 1 - v);
        }
        return sum;
    }
}
