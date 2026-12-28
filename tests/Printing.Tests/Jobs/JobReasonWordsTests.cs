using PrinterApp.Printing.Jobs;
using Xunit;

namespace PrinterApp.Printing.Tests.Jobs;

public class JobReasonWordsTests
{
    [Fact]
    public void Every_registered_reason_has_a_meaning()
    {
        using var stream = typeof(JobReasonWordsTests).Assembly.GetManifestResourceStream("registered-job-reasons")!;
        using var reader = new StreamReader(stream);
        var words = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(w => w[0] != '#').ToList();
        Assert.True(words.Count > 60);
        Assert.DoesNotContain(words, w => JobReasonWords.Meaning(w) == JobCause.Other);
    }

    [Theory]
    [InlineData(JobCause.DocumentUnreadable, "aborted-by-system", "document-format-error")]
    [InlineData(JobCause.PrinterStopped, "job-queued", "printer-stopped")]
    [InlineData(JobCause.Other, "job-printing", "acme-odd")]
    [InlineData(null, "job-printing", "none")]
    public void The_most_telling_reason_wins(JobCause? expected, params string[] reasons) => Assert.Equal(expected, JobReasonWords.Main(reasons));
}
