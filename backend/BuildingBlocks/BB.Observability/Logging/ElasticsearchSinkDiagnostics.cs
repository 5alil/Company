using Serilog.Debugging;

namespace BB.Observability.Logging;

/// <summary>
/// Counts what the Elasticsearch sink could not deliver and writes it to the console (Serilog <see cref="SelfLog"/>)
/// at most once a minute, so a stopped Elasticsearch is visible without flooding the console.
/// </summary>
internal sealed class ElasticsearchSinkDiagnostics : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly Timer _timer;
    private long _dropped;
    private long _failedExports;
    private string? _lastError;

    public ElasticsearchSinkDiagnostics()
    {
        _timer = new Timer(_ => Report(), null, Interval, Interval);
    }

    public long Dropped => Interlocked.Read(ref _dropped);

    public long FailedExports => Interlocked.Read(ref _failedExports);

    /// <summary>The in-memory buffer was full: the event was dropped instead of waited for.</summary>
    public void OnDropped() => Interlocked.Increment(ref _dropped);

    /// <summary>A batch could not be sent (Elasticsearch down, refused, timed out, or answered with an error).</summary>
    public void OnExportFailed(string error)
    {
        Interlocked.Increment(ref _failedExports);
        _lastError = error;
    }

    internal void Report()
    {
        var dropped = Interlocked.Exchange(ref _dropped, 0);
        var failed = Interlocked.Exchange(ref _failedExports, 0);
        if (dropped == 0 && failed == 0)
        {
            return;
        }

        SelfLog.WriteLine(
            "Elasticsearch log sink: {0} log events dropped (buffer full) and {1} batches not delivered in the last minute. Last error: {2}",
            dropped, failed, _lastError ?? "none");
    }

    public void Dispose()
    {
        _timer.Dispose();
        Report();
    }
}
