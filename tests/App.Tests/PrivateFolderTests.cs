using PrinterApp.App.Documents;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class PrivateFolderTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly List<Exception> _reported = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Nothing_is_written_there_once_the_app_closes()
    {
        var copies = new PrivateFolder(_folder.Root, _reported.Add);
        copies.PathOf("a");
        copies.Dispose();
        Assert.Throws<OperationCanceledException>(() => copies.PathOf("b"));
        Assert.Empty(Directory.GetDirectories(_folder.Root));
    }

    [Fact]
    public void A_file_let_go_of_a_moment_later_is_erased_all_the_same()
    {
        FileStream? held = null;
        var copies = new PrivateFolder(_folder.Root, _reported.Add, _ => held?.Dispose());
        held = File.Create(copies.PathOf("a"));
        copies.Dispose();
        Assert.False(held.CanRead);
        Assert.Empty(Directory.GetDirectories(_folder.Root));
        Assert.Empty(_reported);
    }
}
