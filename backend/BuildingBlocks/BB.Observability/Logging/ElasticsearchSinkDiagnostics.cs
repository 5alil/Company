using Serilog.Debugging;

namespace BB.Observability.Logging;

/// <summary>
/// Counts what the Elasticsearch sink could not deliver and writes it to the console (Serilog <see cref="SelfLog"/>)
/// at most once a minute, so a stopped Elasticsearch is visible without flooding the console. The sink's own line per
/// lost batch is filtered out of the console (<see cref="PlatformLoggerFactory"/>): this summary replaces it.
/// </summary>
internal sealed class ElasticsearchSinkDiagnostics : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly Timer _timer;
    private long _dropped;
    private long _lostEvents;
    private long _lostBatches;
    private long _rejected;
    private string? _lastError;

    public ElasticsearchSinkDiagnostics()
    {
        _timer = new Timer(_ => Report(), null, Interval, Interval);
    }

    /// <summary>Events dropped because the in-memory buffer was full, since the last report.</summary>
    public long Dropped => Interlocked.Read(ref _dropped);

    /// <summary>Events of batches given up after the retry (Elasticsearch down, refused, timed out), since the last report.</summary>
    public long LostEvents => Interlocked.Read(ref _lostEvents);

    /// <summary>Batches given up, counted once each whatever the number of attempts, since the last report.</summary>
    public long LostBatches => Interlocked.Read(ref _lostBatches);

    /// <summary>Documents Elasticsearch refused one by one (mapping conflict, missing privilege), since the last report.</summary>
    public long Rejected => Interlocked.Read(ref _rejected);

    /// <summary>The in-memory buffer was full: the event was dropped instead of waited for.</summary>
    public void OnDropped() => Interlocked.Increment(ref _dropped);

    /// <summary>
    /// A bulk request failed (one attempt: Elasticsearch down, refused, timed out, or an error answer). Only the reason is
    /// kept: the batch is counted once, when it is given up (<see cref="OnBatchLost"/>).
    /// </summary>
    public void OnAttemptFailed(string error) => _lastError = error;

    /// <summary>A batch was given up after its last attempt; its events are lost.</summary>
    public void OnBatchLost(int events, string? error = null)
    {
        Interlocked.Increment(ref _lostBatches);
        Interlocked.Add(ref _lostEvents, events);
        if (error is not null)
        {
            _lastError = error;
        }
    }

    /// <summary>Elasticsearch answered, but refused this document (it will not be retried).</summary>
    public void OnRejected(string error)
    {
        Interlocked.Increment(ref _rejected);
        _lastError = error;
    }

    /// <summary>Writes the counts of the last minute and resets them; returns the line, or null when all went well.</summary>
    internal string? Report()
    {
        var dropped = Interlocked.Exchange(ref _dropped, 0);
        var lostEvents = Interlocked.Exchange(ref _lostEvents, 0);
        var lostBatches = Interlocked.Exchange(ref _lostBatches, 0);
        var rejected = Interlocked.Exchange(ref _rejected, 0);
        if (dropped == 0 && lostBatches == 0 && rejected == 0)
        {
            return null;
        }

        var line = FormattableString.Invariant(
            $"Elasticsearch log sink: {dropped} log events dropped (buffer full), {lostEvents} log events in {lostBatches} batches not delivered and {rejected} documents rejected in the last minute. Last error: {_lastError ?? "none"}");
        SelfLog.WriteLine("{0}", line);
        return line;
    }

    public void Dispose()
    {
        _timer.Dispose();
        Report();
    }
}
