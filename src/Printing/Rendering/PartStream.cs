using System.IO.Pipelines;

namespace PrinterApp.Printing.Rendering;

/// <summary>The file of a job, drawn while it is being sent: neither the memory nor the disk ever holds it whole.</summary>
internal sealed class PartStream : IAsyncDisposable
{
    private const int Ahead = 4 * 1024 * 1024;

    private readonly CancellationTokenSource _stop;
    private readonly Pipe _pipe = new(new PipeOptions(pauseWriterThreshold: Ahead, resumeWriterThreshold: Ahead / 2, useSynchronizationContext: false));
    private readonly PartWriter _writer;
    private readonly PrintPart _part;
    private Task _drawing = Task.CompletedTask;

    public PartStream(PartWriter writer, PrintPart part, CancellationToken cancellation)
    {
        (_writer, _part) = (writer, part);
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Content = new(_pipe.Reader.AsStream());
    }

    public WatchedStream Content { get; }

    /// <summary>Starts the drawing. An error of the drawing comes out of <see cref="Content"/>.</summary>
    /// <remarks>A thread of its own: it waits for the printer most of the time.</remarks>
    public void Start() =>
        _drawing = Task.Factory.StartNew(Draw, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>Returns once the document is no longer used.</summary>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _pipe.Reader.CompleteAsync();
        await _drawing;
        _stop.Dispose();
    }

    private void Draw()
    {
        try
        {
            using (var output = new BufferedStream(_pipe.Writer.AsStream(leaveOpen: true), 64 * 1024)) _writer.Write(_part, output, _stop.Token);
            _pipe.Writer.Complete();
        }
#pragma warning disable CA1031 // It is thrown again where the content is read.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _pipe.Writer.Complete(ex);
        }
    }
}
