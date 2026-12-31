using System.Globalization;
using System.Text.RegularExpressions;

namespace PrinterApp.Phone.Tests;

public sealed partial class PhoneCodeTests
{
    [Fact]
    public void The_drawing_has_the_three_marks_that_a_camera_looks_for()
    {
        var code = PhoneCode.Of($"http://192.168.100.200:10247/apps/product/{new string('a', 32)}/");
        var dark = Squares(code);
        // The sizes of a code go four by four from 21.
        Assert.Equal(1, code.Size % 4);
        foreach (var (left, top) in new[] { (0, 0), (code.Size - 7, 0), (0, code.Size - 7) })
        {
            for (var i = 0; i < 7; i++)
            {
                Assert.Contains((left + i, top), dark);
                Assert.Contains((left, top + i), dark);
                Assert.Contains((left + i, top + 6), dark);
                Assert.Contains((left + 6, top + i), dark);
            }
            Assert.DoesNotContain((left + 1, top + 1), dark);
            Assert.Contains((left + 3, top + 3), dark);
        }
        Assert.All(dark, s => Assert.True(s.X >= 0 && s.Y >= 0 && s.X < code.Size && s.Y < code.Size));
    }

    private static HashSet<(int X, int Y)> Squares(PhoneCode code) =>
        [.. Run().Matches(code.Outline).SelectMany(run =>
        {
            int Of(int group) => int.Parse(run.Groups[group].ValueSpan, CultureInfo.InvariantCulture);
            return Enumerable.Range(Of(1), Of(3)).Select(x => (x, Of(2)));
        })];

    [GeneratedRegex(@"M(\d+) (\d+)h(\d+)v1h-\d+z")]
    private static partial Regex Run();
}
