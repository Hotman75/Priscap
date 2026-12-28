using System.Collections.Concurrent;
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
    private readonly Action _sideSent;

    /// <summary>Where each side ends in the file, for those that have not left.</summary>
    private readonly ConcurrentQueue<long> _ends = [];
    private Task _drawing = Task.CompletedTask;

    /// <param name="sideSent">Told when the printer has taken a side, which is long after it was drawn when the printer is slow.</param>
    public PartStream(PartWriter writer, PrintPart part, Action sideSent, CancellationToken cancellation)
    {
        (_writer, _part, _sideSent) = (writer, part, sideSent);
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Content = new(_pipe.Reader.AsStream(), Took);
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

    /// <summary>Only one read runs at a time, so nobody else takes from the queue.</summary>
    private void Took(long count)
    {
        while (_ends.TryPeek(out var end) && end <= count)
        {
            _ends.TryDequeue(out _);
            _sideSent();
        }
    }

    private void Draw()
    {
        try
        {
            using (var output = new CountingStream(new BufferedStream(_pipe.Writer.AsStream(leaveOpen: true), 64 * 1024)))
                _writer.Write(_part, output, () => _ends.Enqueue(output.Count), _stop.Token);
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
