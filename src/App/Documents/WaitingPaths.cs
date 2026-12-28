namespace PrinterApp.App.Documents;

/// <summary>The last few paths that wait for the interface, each under a token.</summary>
internal sealed class WaitingPaths(int most)
{
    private readonly Lock _gate = new();
    private readonly List<(string Token, string Path)> _paths = [];

    public string Put(string path)
    {
        var token = Guid.NewGuid().ToString("N");
        Put(token, path);
        return token;
    }

    public void Put(string token, string path)
    {
        lock (_gate)
        {
            _paths.RemoveAll(p => p.Token == token);
            _paths.Add((token, path));
            if (_paths.Count > most) _paths.RemoveAt(0);
        }
    }

    public string? Find(string token)
    {
        lock (_gate) return _paths.Find(p => p.Token == token).Path;
    }

    public string? Take(string token)
    {
        lock (_gate)
        {
            var path = _paths.Find(p => p.Token == token).Path;
            _paths.RemoveAll(p => p.Token == token);
            return path;
        }
    }

    public void Clear()
    {
        lock (_gate) _paths.Clear();
    }
}
