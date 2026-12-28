using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>What a test may get wrong on purpose.</summary>
public sealed record Envelope
{
    public IppVersion Version { get; init; } = new(2, 0);

    public string Charset { get; init; } = "utf-8";

    public bool HasLanguage { get; init; } = true;

    public bool HasTarget { get; init; } = true;
}

/// <summary>Sends any request, valid or not, without the client of the app.</summary>
public sealed class IppTestClient(HttpClient http, Uri device)
{
    private const int RequestId = 7;

    public static IppAttributes Pwg => Format("image/pwg-raster");

    public static IppAttributes Format(string type) => new IppAttributes().Add("document-format", IppValue.Text(IppTag.MimeMediaType, type));

    public static IppAttributes JobId(int id) => new IppAttributes().Add("job-id", IppValue.Integer(id));

    public static IppAttributes Keywords(string name, params string[] values) => new IppAttributes().Add(name, [.. values.Select(IppValue.Keyword)]);

    public async Task<IppMessage> SendAsync(
        IppOperation operation, IppAttributes? attributes = null, IppAttributes? job = null, byte[]? document = null, Envelope? envelope = null)
    {
        envelope ??= new();
        var all = new IppAttributes().Add("attributes-charset", IppValue.Text(IppTag.Charset, envelope.Charset));
        if (envelope.HasLanguage) all.Add("attributes-natural-language", IppValue.Text(IppTag.NaturalLanguage, "en"));
        if (envelope.HasTarget) all.Add("printer-uri", IppValue.Text(IppTag.Uri, "ipp://127.0.0.1/ipp/print"));
        foreach (var (name, values) in attributes ?? new()) all.Add(name, values);
        List<IppGroup> groups = [new(IppTag.OperationAttributes, all)];
        if (job is not null) groups.Add(new(IppTag.JobAttributes, job));

        var request = new IppMessage(envelope.Version, (ushort)operation, RequestId, groups) { Document = document ?? [] };
        using var response = await PostAsync(IppWriter.Write(request), "application/ipp");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = IppReader.Read(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(RequestId, answer.RequestId);
        return answer;
    }

    public async Task<HttpResponseMessage> PostAsync(ReadOnlyMemory<byte> body, string type)
    {
        using var content = new ReadOnlyMemoryContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return await http.PostAsync(new Uri(device, "ipp/print"), content, TestContext.Current.CancellationToken);
    }

    /// <returns>The attributes of the printer now.</returns>
    public async Task<IppAttributes> PrinterAsync(params string[] requested)
    {
        var answer = await SendAsync(IppOperation.GetPrinterAttributes, requested.Length == 0 ? null : Keywords("requested-attributes", requested));
        Assert.Equal(IppStatus.Ok, answer.Status());
        return answer.Group(IppTag.PrinterAttributes);
    }

    /// <summary>Print-Job, which must be accepted.</summary>
    /// <returns>The number of the job.</returns>
    public async Task<int> PrintAsync(byte[] document, IppAttributes? attributes = null, IppAttributes? job = null)
    {
        var answer = await SendAsync(IppOperation.PrintJob, attributes ?? Pwg, job, document);
        Assert.Equal(IppStatus.Ok, answer.Status());
        return answer.JobId();
    }

    /// <summary>Waits until the job is in this state.</summary>
    /// <param name="condition">Another condition to wait for.</param>
    public async Task<IppAttributes> WaitAsync(int id, int state, Func<IppAttributes, bool>? condition = null)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            var job = (await SendAsync(IppOperation.GetJobAttributes, JobId(id))).Group(IppTag.JobAttributes);
            if (job["job-state"][0].AsInteger() == state && condition?.Invoke(job) != false) return job;
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10), $"The job stayed in this state: {string.Join("; ", job)}");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }
}
