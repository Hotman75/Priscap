using System.Net;

namespace PrinterApp.Updates;

/// <summary>Asks for the latest release, and downloads it. The only place that reaches the internet.</summary>
public sealed class UpdateClient : IDisposable
{
    private const int LongestDescription = 4 << 20, LongestSignature = 4 << 10;

    /// <summary>A server that sends nothing any more.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(60);

    private readonly UpdateFeed _feed;
    private readonly HttpClient _http;

    public UpdateClient(UpdateFeed feed)
    {
        _feed = feed;
        // No cookie: nothing links one request to the next.
        _http = new(new SocketsHttpHandler { UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20) })
        {
            Timeout = Silence,
            MaxResponseContentBufferSize = LongestDescription,
        };
        // GitHub refuses the requests without a name. The version is not told.
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(feed.ProductFileName);
    }

    /// <returns>Null when nothing that can be installed was published.</returns>
    /// <exception cref="HttpRequestException">There is no answer, or not a good one.</exception>
    /// <exception cref="System.Text.Json.JsonException">The answer is not understood.</exception>
    public async Task<Release?> ReadLatestAsync(CancellationToken cancellationToken)
    {
        using var answer = await _http.GetAsync(_feed.Latest, cancellationToken);
        if (answer.StatusCode == HttpStatusCode.NotFound) return null;
        answer.EnsureSuccessStatusCode();
        return ReleaseReader.Read(await answer.Content.ReadAsStringAsync(cancellationToken), _feed.ProductFileName);
    }

    /// <summary>Downloads the package and checks where it comes from. Nothing stays on the disk unless it is authentic.</summary>
    /// <param name="progress">Told the bytes received so far.</param>
    /// <exception cref="UntrustedPackageException">It is not the published file.</exception>
    /// <exception cref="HttpRequestException">There is no answer, not a good one, or the connection was cut.</exception>
    /// <exception cref="IOException">The file cannot be written.</exception>
    public async Task DownloadAsync(Release release, string path, Action<long> progress, CancellationToken cancellationToken)
    {
        var isAuthentic = false;
        try
        {
            var signature = await ReadSignatureAsync(release, cancellationToken);
            await using var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            await ReceiveAsync(release, file, progress, cancellationToken);
            file.Position = 0;
            isAuthentic = PackageSignature.IsValid(_feed.PublicKey, release.PackageName, file, signature);
            if (!isAuthentic) throw new UntrustedPackageException($"{release.PackageName} is not signed by the publisher.");
        }
        finally
        {
            if (!isAuthentic) File.Delete(path);
        }
    }

    private async Task<string> ReadSignatureAsync(Release release, CancellationToken cancellationToken)
    {
        using var answer = await _http.GetAsync(release.SignatureUrl, cancellationToken);
        answer.EnsureSuccessStatusCode();
        var signature = await answer.Content.ReadAsStringAsync(cancellationToken);
        return signature.Length <= LongestSignature ? signature : throw new UntrustedPackageException("The signature is too long.");
    }

    private async Task ReceiveAsync(Release release, FileStream file, Action<long> progress, CancellationToken cancellationToken)
    {
        using var answer = await _http.GetAsync(release.PackageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        answer.EnsureSuccessStatusCode();
        await using var content = await answer.Content.ReadAsStreamAsync(cancellationToken);
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var buffer = new byte[1 << 16];
        long received = 0;
        while (true)
        {
            silence.CancelAfter(Silence);
            int count;
            try
            {
                count = await content.ReadAsync(buffer, silence.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new HttpRequestException("The server stopped sending.");
            }
            catch (IOException ex)
            {
                // Not to be taken for a disk that cannot be written.
                throw new HttpRequestException("The connection was cut.", ex);
            }
            if (count == 0) break;
            received += count;
            // It must not fill the disk either.
            if (received > release.Size) throw new UntrustedPackageException($"{release.PackageName} is longer than announced.");
            await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            progress(received);
        }
        if (received < release.Size) throw new HttpRequestException("The connection was cut before the end.");
    }

    public void Dispose() => _http.Dispose();
}
