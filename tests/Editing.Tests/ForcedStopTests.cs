using System.Diagnostics;
using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

/// <summary>The app is really stopped, from the outside and in the middle of its work.</summary>
public sealed class ForcedStopTests : EditingTest
{
    private const string Role = "EDITING_TEST_STOPPED_IN";
    private const string PasswordRole = "EDITING_TEST_PASSWORD";
    private const string Ready = "ready";

    [Fact]
    public void Fifty_pages_are_found_again_after_a_forced_stop()
    {
        StopAnotherRun(password: null);

        var store = Store();
        var unfinished = Assert.Single(store.FindUnfinished());
        Assert.Equal(("Fifty pages", 50, false), (unfinished.Name, unfinished.PageCount, unfinished.NeedsPassword));
        using (var document = store.Resume(unfinished.Id)!)
        using (var open = document.Open())
        {
            Assert.Equal(Enumerable.Range(1, 50), Ids(document));
            for (var i = 0; i < 50; i++)
            {
                Assert.Equal(i == 0 ? "BRkG" : "RGBk", Corners(open, i));
                if (i > 0) Assert.InRange(open.Draw(i, 72).At(180, 280).R, Samples.Gray(i + 1) - 2, Samples.Gray(i + 1) + 2);
            }
        }
        Assert.Empty(FilesLeft());
        Assert.Empty(Reported);
    }

    [Fact]
    public void A_protected_file_asks_for_its_password_again()
    {
        StopAnotherRun(DocumentPassword);

        Assert.DoesNotContain(FilesLeft().Where(f => f.EndsWith(".json", StringComparison.Ordinal)), f => File.ReadAllText(f).Contains(DocumentPassword, StringComparison.Ordinal));
        var unfinished = Assert.Single(Store().FindUnfinished());
        Assert.True(unfinished.NeedsPassword);
        Assert.Equal(DocumentError.PasswordRequired, Assert.Throws<DocumentException>(() => Store().Resume(unfinished.Id)).Error);
        Assert.Equal(DocumentError.WrongPassword, Assert.Throws<DocumentException>(() => Store().Resume(unfinished.Id, ["no"])).Error);
        using var document = Store().Resume(unfinished.Id, ["no", DocumentPassword])!;
        using var open = document.Open();
        open.Draw(open.PageCount - 1, 40);
    }

    /// <summary>Not a test: what the other run does, until it is stopped.</summary>
    [Fact]
    public void Works_until_it_is_stopped()
    {
        if (Environment.GetEnvironmentVariable(Role) is not { } root) return;
        var document = new WorkStore(Path.Combine(root, "work"), TimeProvider.System, _ => { }).Create("Fifty pages");
        if (Environment.GetEnvironmentVariable(PasswordRole) is { Length: > 0 } password)
        {
            using var file = File.OpenRead(Samples.Document("password.pdf"));
            document.Add(file, password: password, cancellation: Token);
        }
        else
        {
            for (var n = 1; n <= 50; n++) Add(document, n);
            document.Turn(Set(1), 1);
        }
        File.WriteAllText(Path.Combine(root, Ready), "");
        Thread.Sleep(Timeout.Infinite);
    }

    private const string DocumentPassword = "open sesame";

    private void StopAnotherRun(string? password)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!, ["-method", $"{typeof(ForcedStopTests).FullName}.{nameof(Works_until_it_is_stopped)}"])
        {
            RedirectStandardOutput = true,
            Environment = { [Role] = Folder.Root, [PasswordRole] = password },
        };
        using var run = Process.Start(start)!;
        run.OutputDataReceived += (_, _) => { };
        run.BeginOutputReadLine();
        var isReady = SpinWait.SpinUntil(() => File.Exists(Folder[Ready]) || run.HasExited, TimeSpan.FromMinutes(1));
        Assert.True(isReady && !run.HasExited, "The other run did not get there.");
        run.Kill();
        run.WaitForExit();
    }
}
